# Leaf / fruit repair — source handoff 05/11/2026

Status: **source independently reviewed PASS WITH NOTES; APK built and author artifact audit PASS, not installed**. Final author checks: **40/40 noNN PlayMode +156/156 full EditMode PASS**; independent reviewer14/14 focused EditMode +40/40 PlayMode PASS. See [independent source review](../reviews/LEAF-FRUIT-2026-11-05-independent.md) and [APK handoff](LEAF-FRUIT-APK-2026-11-05.md). Earlier37/37+3/3+152/152 and `source-final/` below remain the pre-manual checkpoint. Reviewed exact bytes are in `source-manual-final/` / `source-manual-final.json`; guide links and this handoff were updated after the APK build. Implementer used gpt-6.1-sol/high, current dirty checkout. No commit/stage/push/reset, ADB/install, hardware, service/heartbeat changes, neural forward, model download/train or disease/Task05 work. Unity6000.6.0f1 / URP17.6 / EasyAR4003.2 remain. API/contracts/health semantics unchanged.

## Findings and bounded changes

| ID | Reproduction / source | Result |
|---|---|---|
| FR01 | Original `ArGardenRuntime.FruitPhoto.cs:184` placed46×46 labels at raw centers. Cached raw1246: IDs16/17 overlap,24 crosses the image boundary. | **FIXED presentation**: current `:174–231` clamps label plus selected4px outline, seeks nonoverlap for≤128 labels and draws a noninteractive leader to the unchanged center. All24 retained, including ambiguous17 and partial red24. No count24→22 correction. |
| FR02 | Dense labels can obscure earlier IDs. | **BOUNDED**: full numeric IDs through512 fit; Previous/Next raises selected marker above others. Actual GraphicRaycaster/ExecuteEvents tests hit16/17/24 and selected512. Dense512 does not promise512 simultaneous nonoverlapping labels or48dp targets; navigation controls retain the established large targets. |
| LF01 | Original extractor accepts neutral attached shadow:6575 background pixels made opaque (+38.3% of synthetic leaf area). | **PARTIAL / limitation**: `LeafPhotoExtractor.cs:42–97` retains foreground14/85, uses weak7 continuity barrier and rejects>5% exterior ambiguity. Original14 ambiguity produces a visible warning. Neutral and RGB±3 noisy synthetic shadows are rejected; tinted shadow(170,180,170) remains accepted with warning. This is not general leaf/shadow separation. |
| LF02 | Original enclosed-hole fill made2393 pixels of a synthetic physical hole opaque paper. | **FIXED macro-hole reproduction**: only enclosed components≤max(1,floor(imageArea/4096)) are repaired, retaining source RGB and the outer outline. Limit16 at256² /64 at512²; boundary tests retain a region one pixel above the limit. Macro2393 stays alpha and is visible from both mesh sides. Tiny real holes can be filled; large pale lesions matching background can still become alpha. |
| LF03 | Modern board overwrote the illustration explanation; focus note mentioned only fruit layout. | **FIXED**: `ArGardenRuntime.Modern.cs:186`, `Focus.cs:84` state that photos use an illustrative sample plant. No species/whole-plant/physical3D reconstruction claim. |
| LF04 | No upside-down correction; warnings could be lost when rotating/saving failed, and fixed text height could cover preview. | **FIXED**: `LeafPhoto.cs:123–181` rotates pixels+alpha180° before save, preserves quality note through repeated rotation/save failure, measures title/note and moves cutout/buttons/scroll content.100-character plant names and warning screens verified at1080×1600/1920; reset reflows too. Sideways capture still requires retake with stalk down. |
| LF05 | Removing all hole fill caused real02 lesion speckles to become transparent. | **BOUNDED auto + explicit manual repair**:9 enclosed3×3 pale/grey speckles (81pixels) inside brown/black lesions retain original RGB+opacity. Auto02 recovers109/163 lost pixels,54 pixels in regions36/18 remain alpha. A new manual review control restores those actual closed regions via pointer selection using retained source RGB, with undo. Manual02 reaches24243 opaque, but this does not establish automatic segmentation or general lesion quality. Warning/retake remains. |

The plant still uses original V3 stem, branches, pot, pivot and55 AR /133 dashboard photograph slots. Curved UV mesh, unlit two-sided alpha shader, source RGB, same-photo backside and existing curl/droop/grey behavior remain. This is an illustration from one leaf image. No semantic segmentation model was added.

## Fresh evidence

Root: `unity/evidence/leaf-fruit-20261105/`. All tests use existing public fixtures outside Assets or explicitly named SYNTHETIC fixtures. They do not establish Honor camera, marker tracking, phone FPS, outdoor quality, species, disease or geometric reconstruction accuracy.

## Final manual repair addition

`LeafPhotoRepairSession.cs` owns no Unity asset. It restores only the four-neighbor alpha0 component explicitly clicked by the user; a component connected to texture border/padding is refused, and RGB is untouched. Undo stores at most8 region delta arrays(indices/previous alpha), not8 full textures. After180° rotation, indices map to n−1−i. Transparent RGB is now retained inside the cropped bounding box; padding remainsRGBA0.

The restore/undo row is before the image, after quality text. RawImage receives taps only while restore mode is active. Manual status is separate from quality/disclaimer. Text/title/control/image positions reflow into the existing ScrollRect; Save/Hủy remain in the fixed footer. Only a fresh current-session TryExtract sets `canRestoreSourceRgb=true`; old PNGs are not version-guessed or painted black. The product has no edit-saved-leaf mask route. Guard tests cover old PNG loading with missing transparent RGB and disabled restore/undo/raycast plus a retake explanation.

Final tests and previews:

- `manual-unit/results.xml`:14/14 PASS (four new repair tests plus ten existing leaf tests).
- `manual-pointer/results.xml`:0/2, initial harness expected a rounded child to be the Button GameObject; fixed event hierarchy bubbling, not production behavior. The error remains preserved.
- `manual-pointer-r2/results.xml`:2/2 PASS. Actual GraphicRaycaster hits, pressEventCamera and ExecuteHierarchy reach restore control / image.
- **`manual-final-play/results.xml`:40/40 PASS**. The full prior37 tests plus three manual cases. Source unchanged after this run. Includes actual visible image taps on real02 regions36/18 at1600, exact RGB/alpha, undo through rotation, quality note after save failure, frozen plant ID/persistence, cancel/other plant isolation, legacy capability and eight retry/clear cycles with stable texture count. At1920, a synthetic2393-pixel physical hole stays automatically alpha, is filled only by explicit user selection, then actual Undo returns exactly to auto pixels. This deliberately demonstrates why user correction is not semantic recognition.
- **`manual-final-edit/results.xml`:156/156 PASS**, full EditMode after helper addition. No repeat PlayMode run was needed after the usage reset because source had not changed.
- `manual-final-play/render/leaf-photo/manual-02-source.png`, `manual-02-auto-cutout.png`, `manual-02-after-manual-cutout.png`: original/automatic/manual data. Transparent cutout RGB is now retained, so image viewers that discard alpha may show paper behind the leaf; use the Unity review PNG to inspect actual alpha rendering.
- `manual-02-auto-review-1600.png` and `manual-02-after-manual-review-1600.png`: real Unity before/after manual selection; two petrol holes disappear after the two explicit taps, quality warning/disclaimer and Undo(2) remain.
- `SYNTHETIC-manual-macrohole-{auto,after-user-restore}-1920.png`: explicit synthetic demonstration, not automatic quality.
- `manual-final-play/render/leaf-photo/warning-review-{1600,1920}.png`:100-character title + warning + manual controls, no overlap; lower content scrolls. The two real lesion regions are still alpha in the automatic preview until the user chooses to restore them.

| Run | Result | Meaning |
|---|---:|---|
| `baseline` |0/1, harness serialization error after PNG | Preserved as history; not a valid failure assertion. |
| `repro` |4/7 PASS,3 expected FAIL | Actual Unity overlap, shadow6575 and hole2393 reproductions. |
| `leaf-matrix-before` |1/1 PASS | Extractor-only20 JPG audit with original SHA400522ef…; no semantic ground truth. |
| `repair-check` |17/17 PASS | First repair / conservative gate; superseded coverage6/20, not final policy. |
| `interaction-render` |4/4 PASS | Actual UI raycasts, rotation persistence, real leaf rendering. |
| `weak-support` |12/12 PASS | Hybrid gate development; not final micro-hole policy. |
| `final-play` / `final-r2-play` |32/32 /33/33 PASS | Broader regression before final micro-hole repair; retained history. |
| `speckle-repro` |12/14 PASS,2 expected FAIL | Pale/grey speckles lost before bounded repair. |
| `final-r3-play` |**37/37 PASS** | Final leaf policy, old13 UI/state cases, source RGB/alpha, macro/micro holes, warning/rotation/save failure, both layouts and lifecycle, leaf+6 manual synthetic fruits, curl/grey, leaf reset keeps fruit6. No NN. |
| `final-marker` |**3/3 PASS** | Final4px outline inset, cached24 and actual raycast16/17/24/512, numeric fit/cycle/remove/add. |
| `final-edit` |**152/152 PASS** | Full SmartGarden.Tests EditMode, including contracts/state/crop/UV/store/fruit preprocessing+decode; no NN. |
| `alpha-render` |1/1 PASS | Focused front/back brown RGB and physical-hole alpha, both layouts; repeated in final-r3. |

Primary PNGs to review:

- Before fruit: `baseline/render/fruit-photo/cached24-review.png`.
- After fruit: `final-marker/render/fruit-photo/cached24-review.png`, `cached24-selected24.png`, `SYNTHETIC-dense512-selected512.png`.
- Warning/long name: `final-r3-play/render/leaf-photo/warning-review-1600.png` and `warning-review-1920.png`. Visible residual02 lesion alpha is an acknowledged limitation.
- Real leaves + manual6 fruits: `final-r3-play/render/leaf-photo/SYNTHETIC-count6-leaf-{18_tomato_healthy,08_tomato_septoria_leaf_spot,05_tomato_late_blight}-{PlantTwin,PlantTwin_LOD}.png`. Synthetic count6 was not inferred from these leaf photographs.
- Alpha/curl geometry: `final-r3-play/render/leaf-photo/SYNTHETIC-hole-{front,back,PlantTwin,PlantTwin_LOD}.png`.
- Dashboard and AR: `final-r3-play/render/leaf-photo/portrait-dashboard-photo-note.png`, `portrait-ar-photo-controls.png`.
- `leaf-probes/SYNTHETIC-*.json/png` record each controlled case. Tinted shadow acceptance with warning is retained, not hidden as a segmentation success.

## Twenty-image extractor audit

Before:11 accepted /9 rejected. Final:6 accepted normally +4 warning +10 rejected. `leaf-matrix-comparison.json` contains every filename, result/reason and opaque-pixel count; full cutouts are in before/final-r3 `render/leaf-matrix/`. Only15_tomato_yellow_leaf_curl_virus changes accepted→rejected.02/07/11/16 now warn; the old masks include ambiguous dark tissue/shadow and are not ground truth. No threshold was tuned to force every development image through.

For02: original fill-all24243 opaque; keep-raw24080; bounded micro-repair24189. Remaining54 pixels are not labeled true holes. Original capture/extractor cannot distinguish every pale lesion from paper using RGB alone. Structural rejection is separate from accepted-with-warning. These20 release JPGs were only decoded as fixtures; no disease model/inference/evaluation ran.

## Files, preservation and rerun

`source-final.json` / `source-final/` preserve the seven-file pre-manual checkpoint. `source-manual-final.json` / `source-manual-final/` contain final ten C# files with corresponding meta files plus the guides/ADRs/handoff. New manual source is `Scripts/Twin/LeafPhotoRepairSession.cs`; tests are in `Tests/EditMode/LeafPhotoRepairTests.cs`, `Tests/PlayMode/LeafPhotoManualRuntimeTests.cs` and `LeafFruitRepairTests.cs`. Existing LeafPhotoRuntimeTests is partial and cleans the reserved fixture fruit IDs. Guides and ADR006/007 describe current Field Lens labels, manual repair, legacy restriction and limits. Capture crop, LeafPhotoAppearance, shader, layout assets, health mapper, tracking and pump guards were audited but not rewritten; previous04Nov controlled actual-TakeCapture evidence remains historical, not a new camera run.

Runner `run-tests.ps1` refuses an existing evidence directory/running Unity and backs up/restores dirty-current fonts, URP and ProjectSettings. `protected-restoration-audit.json` records30/30 matching bytes for every run. `userdata-before/` copies preexisting SmartGarden local data (only test/Unity analytics files were present; no preexisting leaf/fruit snapshots). No Git restoration was used. Field Lens04Nov APK still hashes227ae81a0c382233148bb925ff836440c776a2739a73bedb224c8ea07bb1977d; it was not overwritten.

For an independent noNN rerun from repo root, use a fresh absolute directory:

```powershell
$filter = (Get-Content unity/evidence/leaf-fruit-20261105/manual-final-filter.txt -Raw).Trim()
& ./unity/evidence/leaf-fruit-20261105/run-tests.ps1 -EvidenceDirectory '<new-absolute-directory>' -Filter $filter
```

Expected PlayMode count40. The final marker inset was additionally checked by the exact three method names in `final-marker/results.xml`; the whole final filter includes them. Full EditMode uses `-Platform EditMode -Filter SmartGarden.Tests` (156tests). Graphics enabled, no `-nographics`; never filter the entire FruitPhotoRuntimeTests/FruitQualityRuntimeTests classes because they also contain neural tests.

Independent90-review completed PASS WITH NOTES before root granted the distinct build. Unity/GPU/build ownership is returned to root after the APK handoff; no Unity/Python process remains. Physical camera/orientation/permissions, real marker stability, GPU/CPU latency and FPS on Honor remain unverified. APK05Nov is linked in the separate artifact handoff; no installation was performed.
