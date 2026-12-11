#!/usr/bin/env python3
"""
Encode captured 1920x1080 ZENITH trailer PNG frames and BGM into a crisp H.264 MP4.

Default usage:
    python Tools/render_trailer_mp4.py

Self-test mode (no Unity frames required):
    python Tools/render_trailer_mp4.py --selftest
"""

from __future__ import annotations

import argparse
import math
import os
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

import imageio_ffmpeg
import numpy as np
from PIL import Image, ImageDraw


REPO_ROOT = Path(__file__).resolve().parent.parent
DEFAULT_FRAMES_DIR = REPO_ROOT / "Logs" / "Trailer" / "Frames"
DEFAULT_OUTPUT = REPO_ROOT / "Logs" / "Trailer" / "ZENITH_Trailer_v1.mp4"
DEFAULT_BGM_INTRO = REPO_ROOT / "Assets" / "Audio" / "BGM" / "BGM_MainMenu.mp3"
DEFAULT_BGM_CLIMAX = REPO_ROOT / "Assets" / "Audio" / "BGM" / "BGM_Boss_Phase2.mp3"


def count_numbered_frames(frames_dir: Path) -> int:
    if not frames_dir.is_dir():
        return 0
    count = 0
    while (frames_dir / f"frame_{count:05d}.png").is_file():
        count += 1
    return count


def build_audio_filter(
    total_duration: float,
    has_climax_bgm: bool,
    crossfade_at: float | None,
    crossfade_dur: float,
) -> tuple[str, list[str]]:
    """Build ffmpeg filter_complex for single-track or dual-track crossfaded BGM."""
    if not has_climax_bgm or total_duration <= 6.0:
        fade_in = min(0.60, total_duration * 0.20)
        fade_out = min(1.20, total_duration * 0.25)
        fade_out_start = max(0.0, total_duration - fade_out)
        flt = (
            f"[1:a]atrim=0:{total_duration:.3f},asetpts=PTS-STARTPTS,"
            f"afade=t=in:st=0:d={fade_in:.3f},"
            f"afade=t=out:st={fade_out_start:.3f}:d={fade_out:.3f},"
            f"volume=0.90[aout]"
        )
        return flt, []

    cf = max(0.3, min(crossfade_dur, total_duration * 0.15))
    split_time = crossfade_at if crossfade_at is not None else total_duration * 0.52
    split_time = max(cf + 1.0, min(split_time, total_duration - cf - 1.0))

    seg1_dur = split_time + cf * 0.5
    seg2_dur = max(cf + 0.5, total_duration - split_time + cf * 0.5)
    fade_out = min(1.50, total_duration * 0.15)
    fade_out_start = max(0.0, total_duration - fade_out)

    flt = (
        f"[1:a]atrim=0:{seg1_dur:.3f},asetpts=PTS-STARTPTS,"
        f"afade=t=in:st=0:d=0.60,volume=0.88[a1];"
        f"[2:a]atrim=start=8.0:duration={seg2_dur:.3f},asetpts=PTS-STARTPTS,"
        f"volume=0.95[a2];"
        f"[a1][a2]acrossfade=d={cf:.3f}:c1=tri:c2=tri,"
        f"atrim=0:{total_duration:.3f},"
        f"afade=t=out:st={fade_out_start:.3f}:d={fade_out:.3f}[aout]"
    )
    return flt, ["-i"]


def encode_mp4(
    frames_dir: Path,
    output_mp4: Path,
    fps: int,
    crf: int,
    bgm_intro: Path,
    bgm_climax: Path | None,
    crossfade_at: float | None,
    crossfade_dur: float,
) -> int:
    frame_count = count_numbered_frames(frames_dir)
    if frame_count <= 0:
        raise FileNotFoundError(
            f"No sequential frames (frame_00000.png ...) found in {frames_dir}"
        )
    if not bgm_intro.is_file():
        raise FileNotFoundError(f"Intro BGM not found: {bgm_intro}")

    use_climax = bgm_climax is not None and bgm_climax.is_file()
    total_duration = frame_count / float(fps)
    output_mp4.parent.mkdir(parents=True, exist_ok=True)

    ffmpeg_exe = imageio_ffmpeg.get_ffmpeg_exe()
    input_pattern = str(frames_dir / "frame_%05d.png")
    video_filter = (
        "[0:v]scale=1920:1080:force_original_aspect_ratio=decrease,"
        "pad=1920:1080:(ow-iw)/2:(oh-ih)/2,format=yuv420p[vout];"
    )
    audio_filter, _ = build_audio_filter(
        total_duration=total_duration,
        has_climax_bgm=use_climax,
        crossfade_at=crossfade_at,
        crossfade_dur=crossfade_dur,
    )
    filter_complex = video_filter + audio_filter

    cmd = [
        ffmpeg_exe,
        "-y",
        "-framerate",
        str(fps),
        "-i",
        input_pattern,
        "-i",
        str(bgm_intro),
    ]
    if use_climax:
        cmd.extend(["-i", str(bgm_climax)])

    cmd.extend(
        [
            "-filter_complex",
            filter_complex,
            "-map",
            "[vout]",
            "-map",
            "[aout]",
            "-c:v",
            "libx264",
            "-preset",
            "medium",
            "-crf",
            str(crf),
            "-pix_fmt",
            "yuv420p",
            "-c:a",
            "aac",
            "-b:a",
            "192k",
            "-movflags",
            "+faststart",
            "-shortest",
            str(output_mp4),
        ]
    )

    proc = subprocess.run(cmd, capture_output=True, text=True)
    if proc.returncode != 0:
        raise RuntimeError(
            f"ffmpeg exited with code {proc.returncode}:\n{proc.stderr}"
        )
    return frame_count


def verify_mp4_streams(mp4_path: Path, expected_fps: int) -> None:
    if not mp4_path.is_file():
        raise AssertionError(f"Output MP4 does not exist: {mp4_path}")
    size_bytes = mp4_path.stat().st_size
    if size_bytes <= 0:
        raise AssertionError(f"Output MP4 is empty: {mp4_path}")

    ffmpeg_exe = imageio_ffmpeg.get_ffmpeg_exe()
    ffprobe_exe = shutil.which("ffprobe")
    if ffprobe_exe:
        probe = subprocess.run(
            [ffprobe_exe, "-v", "error", "-show_streams", "-of", "compact", str(mp4_path)],
            capture_output=True,
            text=True,
        )
        if probe.returncode != 0:
            raise AssertionError(f"ffprobe failed: {probe.stderr}")
        info = probe.stdout
        if "codec_name=h264" not in info or "width=1920" not in info or "height=1080" not in info:
            raise AssertionError(f"Unexpected video stream metadata:\n{info}")
        if "codec_name=aac" not in info:
            raise AssertionError(f"Missing AAC audio stream:\n{info}")
    else:
        inspect = subprocess.run(
            [ffmpeg_exe, "-hide_banner", "-i", str(mp4_path), "-f", "null", "-"],
            capture_output=True,
            text=True,
        )
        if inspect.returncode != 0:
            raise AssertionError(f"ffmpeg stream decode check failed:\n{inspect.stderr}")
        stderr = inspect.stderr
        if not re.search(r"Video:\s*h264\b", stderr) or "1920x1080" not in stderr:
            raise AssertionError(f"Expected h264 1920x1080 stream not found:\n{stderr}")
        if f"{expected_fps} fps" not in stderr:
            raise AssertionError(f"Expected {expected_fps} fps not found:\n{stderr}")
        if not re.search(r"Audio:\s*aac\b", stderr):
            raise AssertionError(f"Expected AAC audio stream not found:\n{stderr}")


def generate_ink_ember_test_frames(frames_dir: Path, fps: int, seconds: float) -> int:
    """Generate a 1920x1080 Ink & Ember procedural sequence for --selftest."""
    width, height = 1920, 1080
    total_frames = int(round(fps * seconds))
    cx, cy = width // 2, int(height * 0.48)

    # Precompute obsidian base canvas with subtle vertical vignette gradient
    y_norm = np.linspace(-1.0, 1.0, height, dtype=np.float32)[:, None]
    x_norm = np.linspace(-1.0, 1.0, width, dtype=np.float32)[None, :]
    radial = np.sqrt(x_norm * x_norm * 0.75 + y_norm * y_norm)
    vignette = np.clip(1.0 - radial * 0.55, 0.25, 1.0)

    base = np.zeros((height, width, 3), dtype=np.uint8)
    base[:, :, 0] = np.clip(14.0 * vignette, 0, 255).astype(np.uint8)
    base[:, :, 1] = np.clip(11.0 * vignette, 0, 255).astype(np.uint8)
    base[:, :, 2] = np.clip(16.0 * vignette, 0, 255).astype(np.uint8)

    rng = np.random.default_rng(2026)
    num_embers = 32
    ember_x = rng.uniform(180, width - 180, size=num_embers)
    ember_y = rng.uniform(120, height - 120, size=num_embers)
    ember_vy = rng.uniform(60.0, 140.0, size=num_embers)
    ember_r = rng.uniform(2.5, 6.0, size=num_embers)

    for idx in range(total_frames):
        t = idx / float(max(1, total_frames - 1))
        img = Image.fromarray(base.copy())
        draw = ImageDraw.Draw(img, "RGBA")

        # Crimson Zenith sun glow + core
        sun_r = int(170 + 10 * math.sin(t * math.pi * 2.0))
        draw.ellipse(
            [cx - sun_r - 36, cy - sun_r - 36, cx + sun_r + 36, cy + sun_r + 36],
            fill=(224, 58, 36, 48),
        )
        draw.ellipse(
            [cx - sun_r, cy - sun_r, cx + sun_r, cy + sun_r],
            fill=(212, 48, 30, 195),
            outline=(235, 178, 72, 220),
            width=3,
        )

        # Ink obsidian center band + gold/vermilion brush slash
        draw.rectangle([480, cy - 82, 1440, cy + 82], fill=(9, 8, 12, 210))
        slash_w = int(120 + 620 * min(1.0, t * 1.4))
        draw.rectangle(
            [cx - slash_w // 2, cy + 44, cx + slash_w // 2, cy + 50],
            fill=(224, 58, 36, 245),
        )

        # Rising golden embers
        for e in range(num_embers):
            ex = ember_x[e] + math.sin(t * 6.0 + e) * 18.0
            ey = (ember_y[e] - t * ember_vy[e]) % height
            r = ember_r[e]
            draw.ellipse([ex - r, ey - r, ex + r, ey + r], fill=(240, 196, 92, 210))

        img.save(frames_dir / f"frame_{idx:05d}.png", format="PNG", compress_level=1)

    return total_frames


def run_selftest(temp_dir: str | None, fps: int, crf: int) -> int:
    if temp_dir:
        Path(temp_dir).mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="zenith_trailer_selftest_", dir=temp_dir) as tmp:
        tmp_path = Path(tmp)
        frames_dir = tmp_path / "frames"
        frames_dir.mkdir(parents=True, exist_ok=True)
        out_mp4 = tmp_path / "selftest_trailer.mp4"

        generated = generate_ink_ember_test_frames(frames_dir, fps=fps, seconds=2.0)
        encoded = encode_mp4(
            frames_dir=frames_dir,
            output_mp4=out_mp4,
            fps=fps,
            crf=crf,
            bgm_intro=DEFAULT_BGM_INTRO,
            bgm_climax=None,
            crossfade_at=None,
            crossfade_dur=0.5,
        )
        verify_mp4_streams(out_mp4, expected_fps=fps)
        size_kb = out_mp4.stat().st_size / 1024.0
        print(
            f"MP4_SELFTEST_OK frames={generated}/{encoded} size_kb={size_kb:.1f} "
            f"res=1920x1080 fps={fps}"
        )
    return 0


def parse_args(argv: list[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Encode ZENITH trailer PNG sequence + BGM into 1920x1080 H.264 MP4."
    )
    parser.add_argument("--frames-dir", type=Path, default=DEFAULT_FRAMES_DIR)
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT)
    parser.add_argument("--fps", type=int, default=24)
    parser.add_argument("--crf", type=int, default=18)
    parser.add_argument("--bgm-intro", type=Path, default=DEFAULT_BGM_INTRO)
    parser.add_argument("--bgm-climax", type=Path, default=DEFAULT_BGM_CLIMAX)
    parser.add_argument("--crossfade-at", type=float, default=None)
    parser.add_argument("--crossfade-dur", type=float, default=1.6)
    parser.add_argument("--selftest", action="store_true")
    parser.add_argument(
        "--temp-dir",
        type=str,
        default=None,
        help="Optional parent directory for --selftest temporary files.",
    )
    return parser.parse_args(argv)


def main(argv: list[str] | None = None) -> int:
    args = parse_args(argv if argv is not None else sys.argv[1:])
    if args.selftest:
        return run_selftest(temp_dir=args.temp_dir, fps=args.fps, crf=args.crf)

    encoded = encode_mp4(
        frames_dir=args.frames_dir,
        output_mp4=args.output,
        fps=args.fps,
        crf=args.crf,
        bgm_intro=args.bgm_intro,
        bgm_climax=args.bgm_climax,
        crossfade_at=args.crossfade_at,
        crossfade_dur=args.crossfade_dur,
    )
    verify_mp4_streams(args.output, expected_fps=args.fps)
    size_mb = args.output.stat().st_size / (1024.0 * 1024.0)
    print(
        f"MP4_RENDER_OK frames={encoded} duration={encoded / float(args.fps):.2f}s "
        f"size_mb={size_mb:.2f} output={args.output}"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
