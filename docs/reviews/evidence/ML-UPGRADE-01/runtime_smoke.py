"""Reviewer-only small CPU runtime check. SMOKE_NOT_RELEASE; no downloads/training run."""
import hashlib
import json
import os
from pathlib import Path
import tempfile
import sys
import base64
import zlib
import subprocess
import importlib.metadata

os.environ['MPLBACKEND'] = 'Agg'
ROOT = Path(__file__).resolve().parents[4]
HERE = Path(__file__).resolve().parent
nbpath = ROOT/'ml/experiments/upgrade01/train_upgrade01_native.ipynb'
notebook = json.loads(nbpath.read_text(encoding='utf-8'))
# Names normally imported by setup; skip its pip/cache/Drive side effects.
namespace = {'__name__': 'review_smoke', 'os': os, 'sys': sys, 'json': json,
             'base64': base64, 'zlib': zlib, 'hashlib': hashlib, 'Path': Path,
             'subprocess': subprocess, 'importlib': importlib}
# Execute exactly the shipped definition cells, without setup/download/train cells.
for cell in notebook['cells']:
    if cell['id'] in ('protocol', 'data-definitions', 'model-definitions', 'evaluation-definitions'):
        exec(compile(''.join(cell['source']), cell['id'], 'exec'), namespace)
torch = namespace['torch']
np = namespace['np']
torch.set_num_threads(1)
namespace['LABELS'] = json.loads((ROOT/'docs/contracts/labels.json').read_text())
namespace['PREPROCESS'] = json.loads((ROOT/'ml/artifacts/release/preprocess.json').read_text())
namespace['POLICY'] = json.loads((ROOT/'ml/experiments/upgrade01/policy.json').read_text())
namespace['SOURCE_ID'] = notebook['metadata']['source_id']
model = namespace['new_model'](pretrained=False).cpu()
torch.manual_seed(42)
optimizer = torch.optim.AdamW(model.parameters(), lr=0.00001)
model.train()
x = torch.rand(2, 3, 224, 224)
loss = torch.nn.functional.cross_entropy(model(x), torch.tensor([0, 9]), label_smoothing=.1)
loss.backward()
optimizer.step()
assert torch.isfinite(loss)
with tempfile.TemporaryDirectory(prefix='sg-review-smoke-') as temporary:
    folder = Path(temporary)
    namespace['OUT'] = folder
    rows = []
    from PIL import Image
    for i, size in enumerate([(330, 250), (220, 320)]):
        path = folder/f'synthetic-{i}.png'
        Image.new('RGB', size, (60+i*30, 120, 40)).save(path)
        rows.append(dict(path=path.name, sha256=hashlib.sha256(path.read_bytes()).hexdigest(),
                         label=namespace['LABELS'][i]))
    namespace['RESOLVED'] = {r['path']: str(folder/r['path']) for r in rows}
    logits, truth = namespace['infer_rows'](model, rows, 'cpu')
    assert logits.shape == (2, 10) and truth == [0, 1]
    metrics = namespace['metrics_for'](truth, namespace['softmax_values'](logits))
    namespace['plot_evaluation']('SMOKE_NOT_RELEASE', rows, namespace['softmax_values'](logits), truth, .6)
    checkpoint = folder/'best.pt'
    torch.save(dict(model=model.state_dict(), identity={'policy': namespace['POLICY']}, metrics=metrics), checkpoint)
    state = torch.load(checkpoint, map_location='cpu', weights_only=True)
    model.load_state_dict(state['model'])
    calibrated = namespace['TemperatureModel'](model, 1.5).cpu().eval()
    onnxpath = folder/'smoke.onnx'
    torch.onnx.export(calibrated, torch.zeros(1,3,224,224), str(onnxpath), opset_version=17,
        input_names=['input'], output_names=['logits'],
        dynamic_axes={'input': {0:'batch'}, 'logits':{0:'batch'}}, dynamo=False)
    namespace['onnx'].checker.check_model(namespace['onnx'].load(onnxpath))
    options = namespace['ort'].SessionOptions()
    options.intra_op_num_threads = options.inter_op_num_threads = 1
    session = namespace['ort'].InferenceSession(str(onnxpath), options, providers=['CPUExecutionProvider'])
    maximum = 0.
    for batch in (1,2):
        sample = torch.rand(batch,3,224,224)
        with torch.inference_mode():
            pt = calibrated(sample).softmax(1).numpy()
        on = torch.from_numpy(session.run(['logits'], {'input':sample.numpy()})[0]).softmax(1).numpy()
        assert np.array_equal(pt.argmax(1), on.argmax(1))
        maximum = max(maximum,float(abs(pt-on).max()))
    assert maximum < 1e-4
result = dict(status='PASS_SMOKE_NOT_RELEASE', notebook_sha256=hashlib.sha256(nbpath.read_bytes()).hexdigest(),
    source_id=notebook['metadata']['source_id'], actual_shipped_definition_cells=True,
    cpu_only=True, optimizer_steps=1, batch=2, images='2 synthetic RGB PNG, portrait/landscape',
    pretrained_download=False, full_training=False, quality_accuracy_claim=False,
    transforms_inference_metrics_plot_checkpoint_weights_only=True,
    onnx_opset=17, dynamic_batches=[1,2], max_softmax_abs_error=maximum,
    torch=torch.__version__, torchvision=namespace['torchvision'].__version__,
    onnx=namespace['onnx'].__version__, onnxruntime=namespace['ort'].__version__,
    colab_gpu_runtime_verified=False, temporary_artifacts_removed=True)
(HERE/'runtime-smoke.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
print(json.dumps(result))
