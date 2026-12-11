# Stage 2: Xích Nhật Cốc — World-Building Audit Verdict

Generated: `2026-12-11 11:15:30` | Unity `6000.6.7f1` | Seed `202602`

## 1. Level Gym (`Stage2_SunburnGym.unity`) — Camera Boom & Metrics

| Arch Name | Size (W × H) | Camera Boom Clip Fraction | Status |
|---|---|---|---|
| `Arch_1.4x2.4m_Tight` | From name | `0,0%` | **Reference** |
| `Arch_2.0x3.0m_Marginal` | From name | `0,0%` | **Reference** |
| `Arch_2.5x3.2m_Stage2Min` | From name | `0,0%` | **PASS** |
| `Arch_3.5x4.0m_MainGate` | From name | `0,0%` | **PASS** |

| Capture | Mean Luma | Mean Sat | Magenta % | Verdict |
|---|---|---|---|---|
| `gym_overview.png` | `0,704` | `0,626` | `0,00%` | **PASS** |
| `gym_arches.png` | `0,664` | `0,587` | `0,00%` | **PASS** |

## 2. Stage 2: Xích Nhật Cốc (`Stage2_SunburnRidge.unity`)

- **TerrainData:** `1025×1025, patch=16, layers=4`
- **Renderers / Estimated Mesh Triangles:** `688` MeshRenderers, `~82.318` triangles
- **Missing Scripts / Magenta Error Shaders:** `0` / `0`
- **Fog Baseline:** `fog=True`, `mode=Exponential`, `density=0,0020`, `color=#DEB885`

### Fog-OFF Layout Sheet

| Capture | Mean Luma | Mean Sat | Magenta % | Verdict |
|---|---|---|---|---|
| `A_SpawnSightline_fogOff.png` | `0,594` | `0,649` | `0,00%` | **PASS** |
| `B_Zone2Waystation_fogOff.png` | `0,594` | `0,607` | `0,00%` | **PASS** |
| `C_Zone3SolarCanyon_fogOff.png` | `0,580` | `0,634` | `0,00%` | **PASS** |
| `D_Zone4MirrorRuins_fogOff.png` | `0,568` | `0,608` | `0,00%` | **PASS** |
| `E_Zone5DryLakebed_fogOff.png` | `0,533` | `0,615` | `0,00%` | **PASS** |
| `F_Zone6Sundial_fogOff.png` | `0,597` | `0,628` | `0,00%` | **PASS** |
| `G_AerialOverview_fogOff.png` | `0,611` | `0,632` | `0,00%` | **PASS** |

### Fog-ON Atmosphere Sheet

| Capture | Mean Luma | Mean Sat | Magenta % | Verdict |
|---|---|---|---|---|
| `A_SpawnSightline_fogOn.png` | `0,604` | `0,631` | `0,00%` | **PASS** |
| `B_Zone2Waystation_fogOn.png` | `0,612` | `0,578` | `0,00%` | **PASS** |
| `C_Zone3SolarCanyon_fogOn.png` | `0,590` | `0,614` | `0,00%` | **PASS** |
| `D_Zone4MirrorRuins_fogOn.png` | `0,584` | `0,582` | `0,00%` | **PASS** |
| `E_Zone5DryLakebed_fogOn.png` | `0,548` | `0,589` | `0,00%` | **PASS** |
| `F_Zone6Sundial_fogOn.png` | `0,608` | `0,606` | `0,00%` | **PASS** |
| `G_AerialOverview_fogOn.png` | `0,659` | `0,551` | `0,00%` | **PASS** |

### Atmosphere Fog Delta Check (`critique.md` Section 5)
- Aerial saturation: `0,632` (fog off) → `0,551` (fog on)
- Eye-level Spawn saturation delta: `0,018`

