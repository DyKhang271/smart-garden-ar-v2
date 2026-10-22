"""Independent read-only checks; does not launch Unity, network, ADB or actuators."""
import hashlib
import json
from pathlib import Path
import re
import subprocess
import xml.etree.ElementTree as ET
import zipfile

ROOT = Path(__file__).resolve().parents[4]
OUT = Path(__file__).resolve().parent
PROJECT = ROOT / 'unity/SmartGardenAR'
ASSETS = PROJECT / 'Assets/_Project'
sha = lambda p: hashlib.sha256(p.read_bytes()).hexdigest()

fixtures = list((ROOT / 'docs/contracts/fixtures').glob('*.json'))
copies = ASSETS / 'Resources/Fixtures'
assert len(fixtures) == 50
assert all(p.read_bytes() == (copies / p.name).read_bytes() for p in fixtures)
assert len(list(copies.glob('*.json'))) == 50

art = ASSETS / 'Art/TomatoV3Preview'
provenance = json.loads((art / 'provenance.json').read_text())
checked_assets = []
for key, sub, origin in [('sha256', '', 'source'), ('parts_sha256', 'Parts', 'parts_source')]:
    for name, expected in provenance[key].items():
        local, source = art / sub / name, ROOT / provenance[origin] / name
        if name == 'PartManifest.json':
            source = ROOT.parent / 'asset-sources/SmartGarden_Tomato_Unity_V3/Validation/PartManifest.json'
        assert sha(local) == expected == sha(source), name
        checked_assets.append(name)

reports = {}
for name in ['editmode-final.xml', 'editmode-post-apk.xml', 'mock-navigation-resume.xml', 'network-playmode.xml']:
    root = ET.parse(ROOT / 'unity/evidence' / name).getroot()
    reports[name] = {k: root.get(k) for k in ['result', 'total', 'passed', 'failed', 'start-time', 'end-time']}
    assert root.get('result') == 'Passed' and root.get('failed') == '0'

player = Path('C:/Program Files/Unity/Hub/Editor/6000.6.0f1/Editor/Data/PlaybackEngines/AndroidPlayer')
tools = player / 'SDK/build-tools/36.0.0'
apk = PROJECT / 'Builds/SmartGarden-v2-phase07.apk'
inspection = json.loads((ROOT / 'unity/evidence/apk-inspection.json').read_text())
assert sha(apk) == inspection['sha256']
def run(*args):
    return subprocess.check_output([str(a) for a in args], encoding='utf-8', errors='replace', stderr=subprocess.STDOUT)
manifest = run(tools / 'aapt2.exe', 'dump', 'xmltree', apk, '--file', 'AndroidManifest.xml')
badging = run(tools / 'aapt2.exe', 'dump', 'badging', apk)
signature = run(player / 'OpenJDK/bin/java.exe', '-jar', tools / 'lib/apksigner.jar', 'verify', '--verbose', apk)
assert "package: name='com.smartgarden.ar.v2'" in badging
assert re.search(r'(?:minSdkVersion|sdkVersion):\x2726\x27', badging)
assert "targetSdkVersion:'36'" in badging
for value in ['android:debuggable', 'android:usesCleartextTraffic']:
    assert re.search(re.escape(value) + r'[^\n]*=true', manifest)
assert 'android.permission.INTERNET' in manifest
for value in ['READ_PHONE_STATE', 'READ_EXTERNAL_STORAGE', 'WRITE_EXTERNAL_STORAGE', 'android.hardware.camera.ar']:
    assert value not in manifest
# Optional SDK bindings are allowed; no required ARCore application metadata.
assert not re.search(r':name[^\n]*="com.google.ar.core"[^\n]*\n\s+A:[^\n]*:value[^\n]*="required"', manifest)
assert 'Verified using v2 scheme (APK Signature Scheme v2): true' in signature
with zipfile.ZipFile(apk) as z:
    libs = [name for name in z.namelist() if name.startswith('lib/') and name.endswith('.so')]
    assert {name.split('/')[1] for name in libs} == {'arm64-v8a'}
    assert 'lib/arm64-v8a/libil2cpp.so' in libs

result = {
    'result': 'passed', 'fixtures_byte_equal': len(fixtures),
    'source_assets_verified': len(checked_assets),
    'implementer_xml_metadata_only_not_reviewer_runtime': reports,
    'apk_bytes': apk.stat().st_size, 'apk_sha256': sha(apk),
    'reviewer_apk_signature_manifest_abi': 'passed',
    'phone_tested': False, 'unity_runtime_rerun': False,
    'source_sha256': {str(p.relative_to(ROOT)): sha(p) for p in (ASSETS / 'Scripts').rglob('*.cs')},
}
(OUT / 'static-results.json').write_text(json.dumps(result, indent=2) + '\n', encoding='utf-8')
print(json.dumps({k: v for k, v in result.items() if k not in ['source_sha256', 'implementer_xml_metadata_only_not_reviewer_runtime']}, indent=2))
