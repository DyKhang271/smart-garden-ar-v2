# APK leaf / fruit repair —05/11/2026

**Built and author artifact inspection PASS; not installed, independent APK audit pending.** Source independently passed with notes before root granted this build. No tests were repeated merely to build. No neural forward, model/training change, ADB/install, hardware, service/heartbeat or Git staging/commit/push/reset action occurred.

## Artifact for later installation

- [SmartGarden-v2-leaf-fruit-repair-20261105.apk](../../unity/SmartGardenAR/Builds/SmartGarden-v2-leaf-fruit-repair-20261105.apk): **123.331.598 bytes**.
- SHA256 **`8c230fd25a7586add59e0728784ed15190e33b6a08845fdf99d287bc736d5930`**.
- Package `com.smartgarden.ar.v2`, ARM64-only / IL2CPP, min SDK26 / target SDK36, CAMERA + INTERNET. No required ARCore, phone-state or legacy-storage permission.
- v2 signature verified. Certificate SHA256 `f434f3715fb5031df606cfb5abde40b1bbd5f10d841e09a774a8ba2d43f224e0` matches04Nov Field Lens, leaf-photo R2 and fruit-count02Nov. Same package/signing supports an update path; actual phone upgrade/data preservation has not been tested in this run.
- Development/debuggable and cleartext traffic remain enabled as in the existing demo. This is not a production-hardened or phone-performance release claim.
- [Field Lens04Nov APK](../../unity/SmartGardenAR/Builds/SmartGarden-v2-field-lens-20261104.apk) remains byte-identical at SHA `227ae81a0c382233148bb925ff836440c776a2739a73bedb224c8ea07bb1977d`; all seven previous APKs are preserved.

## Included behavior and limits

Fruit labels stay within image bounds including selected outline; cached24 keeps all24 with original centers/bboxes. IDs16/17 no longer overlap in that fixture,24 remains a partial red fruit at the edge, and numeric labels / selection reach512. This fixes presentation, not detection accuracy; the Laboro model and thresholds remain unchanged.

Leaf review adds180° rotation, visible quality warnings, bounded micro-hole repair, explicit closed-region restore and undo of the latest8 regions. Transparent source RGB is retained only for fresh cutouts; old PNGs missing that RGB are not painted black or version-guessed. Manual correction, tinted shadows, pale lesions and tiny true perforations retain the limitations in [source handoff](LEAF-FRUIT-REPAIR-2026-11-05.md). It remains a sample tomato frame illustrated with a leaf photograph; no whole-plant/species/true3D reconstruction from one leaf.

[Independent source review](../reviews/LEAF-FRUIT-2026-11-05-independent.md) ran14/14 focused EditMode +40/40 PlayMode, validated contracts and2204/2204 source/settings/package hashes. Author full156 EditMode +40 PlayMode had already passed. Camera/permissions/orientation, touch, marker tracking, latency, FPS and native memory on Honor still require device checks after the user elects to install.

## Build and preservation evidence

Evidence: `unity/evidence/leaf-fruit-build-20261105/`.

- `build.json`: Unity6000.6.0f1, Succeeded,0 errors,133.864731seconds. Native EasyAR license configured and matching Android package/variant booleans true. No package/license guard change.
- Only editor source addition after source review: `Phase09Build.BuildLeafFruitRepair`, two statement lines plus blank, calling existing BuildTo with a distinct APK/evidence path. `wrapper-proof.json` removes precisely that block and reconstructs original SHA `9121e3070e1e0acad3adc295c5f523d1c7e6fa466424c0f116baa3399c1ebda1`; final wrapper source SHA `044262e2703fdeaa7de34ee3266c22aea73c1c809cebfaa9d7985239ff49c880`. No reviewed runtime/assets changed.
- `source-before.json` locks2204 Assets/Packages/ProjectSettings files, with exact dirty-current byte backup at `.utmp/leaf-fruit-build-1105-protected/`. `restoration.json` restores only build-induced ProjectSettings and URPglobal changes. **2204/2204 match**,0 unexpected new source files. No restoration from Git.
- `old-apks-before.json` / `final-source-audit.json`:7/7 prior APK hashes unchanged. `user-photos-before.json` / `user-photos-after.json`: all local leaf/fruit data unchanged (none present); no phone data accessed.
- `apk-inspection.json`: manifest/ABI/SDK/package/permission/v2-signature checks. `signature-continuity.json`: actual certificate verification against three existing APKs. `final-source-audit.json`: ZIP CRC PASS, source/model/data preservation.
- `license-log-audit.json` and `license-chunk-audit.json`: no full private key or any of3470 sliding64-character private-key windows found in build log. Only booleans/counts emitted. Temporary generated private resource and meta are absent from source after build; this does not assert the runtime license is absent from the packaged app.
- Laboro source SHA remains `0de233be5f31b89ab1482268ff7e72aca0ebb5917bf92afb500de79c0476a86a`. No CamThink promotion or new accuracy claim. Source model hash is not a claim that Unity's serialized packed model matches raw ONNX bytes.
- `apk-size-delta.json` / `apk-overhead-comparison.json`: new APK is smaller than04Nov, but both archives have711 active entries and compressed active payload109073661→109088032bytes. The file-size difference is dominated by archive layout gaps; it is not evidence that the model was removed or compressed into a different model.

Runner `.utmp/build-leaf-fruit-repair-1105.ps1` and verifier `.utmp/verify-leaf-fruit-repair-1105.py` completed. Unity/ShaderCompiler/Python processes are absent and Unity/build/GPU ownership is returned to root. Independent artifact review can now inspect without a new build. No APK has been installed.
