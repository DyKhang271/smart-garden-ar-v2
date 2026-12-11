"""Frozen ConvNeXt-Tiny with an epoch-trained disease head and source-balanced validation."""
import json
import os
import traceback
from datetime import datetime
from pathlib import Path
import numpy as np
import torch
from torch import nn
from torchvision.models import convnext_tiny
import run_adapter as a

ML=a.ROOT.parents[1]
RUN=a.ROOT/"outputs/convnext-100-p30"
PREV=a.ROOT/"outputs/expanded-01"
SEED=20261126

def note(message):
    with (RUN/"training.log").open("a",encoding="utf-8") as f:
        f.write(f"{datetime.now().isoformat(timespec='seconds')} {message}\n")
    print(message,flush=True)

def main():
    torch.manual_seed(SEED)
    torch.set_num_threads(3)
    torch.set_num_interop_threads(1)
    split=PREV/"split.json"
    assert a.file_sha(split)==a.read_json(PREV/"locked-selection.json")["split"]
    sets=a.read_json(split)
    weights=Path(torch.hub.get_dir())/"checkpoints/convnext_tiny-983f1562.pth"
    source=a.file_sha(weights)
    if not source.startswith("983f1562"):raise ValueError("Unexpected ConvNeXt weights")
    a.atomic_json(RUN/"protocol.json",dict(seed=SEED,max_epochs=100,patience=30,
        selection="mean of field-select and PV-validation macro F1, first highest wins",
        split_sha=a.file_sha(split),weights=source,backbone="frozen ImageNet ConvNeXt Tiny",
        optimizer="AdamW",lr=.0005,batch_size=128,label_smoothing=.06,field_sampling_mass=.5))
    net=convnext_tiny(weights=None)
    net.load_state_dict(torch.load(weights,map_location="cpu",weights_only=True))
    dim=net.classifier[-1].in_features
    net.classifier[-1]=nn.Identity()
    net.eval().requires_grad_(False)
    def features(role):
        rows=sets[role]
        chunks=[]
        note(f"Extracting {role} features: {len(rows)} photos")
        for i,b in enumerate(a.batches(rows,ML,8)):
            with torch.inference_mode():chunks.append(net(torch.from_numpy(b)).clone())
            if (i+1)%100==0:note(f"{role} features {min((i+1)*8,len(rows))}/{len(rows)}")
        return torch.cat(chunks)
    train=sets["train"]
    x=features("train")
    select,pv=features("select"),features("pv_val")
    y=torch.tensor([a.LABELS.index(r["label"]) for r in train])
    field=np.array([r["domain"]!="pv" for r in train])
    sampler=torch.tensor(a.train_weights(y.numpy(),field,.5),dtype=torch.double)
    head=nn.Sequential(nn.LayerNorm(dim),nn.Linear(dim,256),nn.GELU(),nn.Dropout(.25),nn.Linear(256,len(a.LABELS)))
    opt=torch.optim.AdamW(head.parameters(),lr=.0005,weight_decay=.01)
    loss_fn=nn.CrossEntropyLoss(label_smoothing=.06)
    best=-1.;best_epoch=0
    for epoch in range(1,101):
        head.train()
        ids=torch.multinomial(sampler,len(train),replacement=True)
        loss_sum=0.
        for idx in ids.split(128):
            opt.zero_grad(set_to_none=True)
            loss=loss_fn(head(x[idx]),y[idx])
            loss.backward()
            torch.nn.utils.clip_grad_norm_(head.parameters(),2.)
            opt.step()
            loss_sum+=float(loss.detach())*len(idx)
        head.eval()
        with torch.inference_mode():
            s=a.metrics(a.scored(sets["select"],head(select).numpy()))
            v=a.metrics(a.scored(sets["pv_val"],head(pv).numpy()))
        quality=(s["macro_f1"]+v["macro_f1"])/2
        if quality>best+1.e-8:
            best,best_epoch=quality,epoch
            torch.save(head.state_dict(),RUN/"best-head.pt")
        note(f"epoch={epoch}/100 loss={loss_sum/len(train):.5f} field_f1={s['macro_f1']:.5f} pv_f1={v['macro_f1']:.5f} best_epoch={best_epoch} stale={epoch-best_epoch}/30")
        if epoch-best_epoch>=30:break
    head.load_state_dict(torch.load(RUN/"best-head.pt",weights_only=True));head.eval()
    with torch.inference_mode():cal_logits=head(features("cal")).numpy()
    quality=a.read_json(a.PREVIOUS/"policy.json")
    cal=a.calibrate(a.scored(sets["cal"],cal_logits),[],quality)
    temp=cal["temperature"]
    a.atomic_json(RUN/"selection-lock.json",dict(best_epoch=best_epoch,epochs_run=epoch,score=best,
        temperature=temp,head=a.file_sha(RUN/"best-head.pt"),calibration=cal))
    note(f"Training finished at {epoch}; selected epoch {best_epoch}; evaluating locked model")
    results={}
    for role in ("pv_test","legacy_test","ood_stress"):
        with torch.inference_mode():z=head(features(role))/temp
        if role=="ood_stress":results[role]=dict(n=len(z),accepted=int((z.softmax(1).amax(1)>=.6).sum()))
        else:results[role]=a.metrics(a.scored(sets[role],z.numpy()))
    a.atomic_json(RUN/"result.json",results)
    class Serving(nn.Module):
        def forward(self,b):return self.classifier(self.encoder(b))/temp
    model=Serving()
    model.encoder=net
    model.classifier=head
    model.eval()
    dummy=torch.zeros(1,3,224,224)
    torch.onnx.export(model,dummy,str(RUN/"candidate.onnx"),input_names=["input"],output_names=["logits"],
                      opset_version=17,dynamic_axes={"input":{0:"batch"},"logits":{0:"batch"}})
    runtime=a.session(str(RUN/"candidate.onnx"),2)
    errors=[];matches=0;total=0
    for inputs in a.batches((sets["legacy_test"]+sets["pv_test"])[:200],ML,4):
        with torch.inference_mode():expected=model(torch.from_numpy(inputs)).numpy()
        actual=runtime.run(["logits"],{"input":inputs})[0]
        errors.append(float(abs(expected-actual).max()))
        matches+=int((expected.argmax(1)==actual.argmax(1)).sum());total+=len(actual)
    a.atomic_json(RUN/"parity.json",dict(n=total,top1_matches=matches,max_logit_error=max(errors),sha256=a.file_sha(RUN/"candidate.onnx")))
    note(f"DONE. Exported research candidate; ONNX top1 parity {matches}/{total}.")

if __name__=="__main__":
    RUN.mkdir(exist_ok=False)
    try:main()
    except BaseException:
        note(traceback.format_exc())
        raise
