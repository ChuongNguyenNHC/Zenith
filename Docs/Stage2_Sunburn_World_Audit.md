# Stage 2: Xích Nhật Cốc — World-Building Audit Verdict

Generated: `2026-12-11 16:10:20` | Unity `6000.6.7f1` | Seed `202602`

## 1. Level Gym (`Stage2_SunburnGym.unity`) — Camera Boom & Metrics

| Arch Name | Size (W × H) | Camera Boom Clip Fraction | Status |
|---|---|---|---|
| `Arch_1.4x2.4m_Tight` | From name | `0,0%` | **Reference** |
| `Arch_2.0x3.0m_Marginal` | From name | `0,0%` | **Reference** |
| `Arch_2.5x3.2m_Stage2Min` | From name | `0,0%` | **PASS** |
| `Arch_3.5x4.0m_MainGate` | From name | `0,0%` | **PASS** |

| Capture | Mean Luma | Mean Sat | Magenta % | Verdict |
|---|---|---|---|---|
| `gym_overview.png` | `0,260` | `0,494` | `0,00%` | **PASS** |
| `gym_arches.png` | `0,651` | `0,601` | `0,00%` | **PASS** |

## 2. Stage 2: Xích Nhật Cốc (`Stage2_SunburnRidge.unity`)

- **TerrainData:** `1025×1025, patch=16, layers=4`
- **Renderers / Estimated Mesh Triangles:** `1051` MeshRenderers, `~138.492` triangles
- **Missing Scripts / Magenta Error Shaders:** `0` / `0`
- **Fog Baseline:** `fog=True`, `mode=Exponential`, `density=0,0020`, `color=#DEB885`

### Fog-OFF Layout Sheet

| Capture | Mean Luma | Mean Sat | Magenta % | Verdict |
|---|---|---|---|---|
| `A_SpawnSightline_fogOff.png` | `0,591` | `0,653` | `0,00%` | **PASS** |
| `B_Zone2Waystation_fogOff.png` | `0,592` | `0,609` | `0,00%` | **PASS** |
| `C_Zone3SolarCanyon_fogOff.png` | `0,549` | `0,662` | `0,00%` | **PASS** |
| `D_Zone4MirrorRuins_fogOff.png` | `0,555` | `0,619` | `0,00%` | **PASS** |
| `E_Zone5DryLakebed_fogOff.png` | `0,523` | `0,624` | `0,00%` | **PASS** |
| `F_Zone6Sundial_fogOff.png` | `0,558` | `0,690` | `0,00%` | **PASS** |
| `G_AerialOverview_fogOff.png` | `0,610` | `0,633` | `0,00%` | **PASS** |

### Fog-ON Atmosphere Sheet

| Capture | Mean Luma | Mean Sat | Magenta % | Verdict |
|---|---|---|---|---|
| `A_SpawnSightline_fogOn.png` | `0,602` | `0,634` | `0,00%` | **PASS** |
| `B_Zone2Waystation_fogOn.png` | `0,610` | `0,578` | `0,00%` | **PASS** |
| `C_Zone3SolarCanyon_fogOn.png` | `0,563` | `0,632` | `0,00%` | **PASS** |
| `D_Zone4MirrorRuins_fogOn.png` | `0,574` | `0,587` | `0,00%` | **PASS** |
| `E_Zone5DryLakebed_fogOn.png` | `0,540` | `0,592` | `0,00%` | **PASS** |
| `F_Zone6Sundial_fogOn.png` | `0,576` | `0,648` | `0,00%` | **PASS** |
| `G_AerialOverview_fogOn.png` | `0,659` | `0,551` | `0,00%` | **PASS** |

### Atmosphere Fog Delta Check (`critique.md` Section 5)
- Aerial saturation: `0,633` (fog off) → `0,551` (fog on)
- Eye-level Spawn saturation delta: `0,018`

### Stage 2 Live Encounters & Summit Portal

| Capture | Mean Luma | Mean Sat | Magenta % | Verdict |
|---|---|---|---|---|
| `s2_z2_camp_enemies.png` | `0,529` | `0,591` | `0,00%` | **PASS** |
| `s2_z6_vanguard_portal.png` | `0,475` | `0,628` | `0,00%` | **PASS** |

## 3. Connected Campaign Hub (`ZenithUnity`) & Stage 1 (`Stage1_MountainForest`)

- **ZenithUnity Missing Scripts / Error Shaders:** `0` / `0`
- **Stage1_MountainForest Missing Scripts / Error Shaders:** `0` / `0`

| Capture | Mean Luma | Mean Sat | Magenta % | Verdict |
|---|---|---|---|---|
| `dojo_campaign_hub.png` | `0,507` | `0,247` | `0,00%` | **PASS** |
| `dojo_stage2_gate.png` | `0,443` | `0,292` | `0,00%` | **PASS** |
| `stage1_gate_camp.png` | `0,432` | `0,500` | `0,00%` | **PASS** |
| `stage1_summit_stage2gate.png` | `0,472` | `0,234` | `0,00%` | **PASS** |

