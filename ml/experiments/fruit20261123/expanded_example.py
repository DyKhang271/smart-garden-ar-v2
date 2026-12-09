"""Render one predetermined outdoor test photograph with the same crop and IoU rules as the audit."""
from pathlib import Path
import numpy as np
from PIL import Image,ImageDraw,ImageFont
from ultralytics import YOLO
from expanded_audit import ROOT,test_images,capture
from reflection import cpu_session,prepare_rgb,decode
from evaluation import iou


def main():
    run=ROOT/"data/training-nov26"
    # First source hash among outdoor test photos with four or more labelled fruit in the capture.
    for _,source,id_,path,boxes in sorted(test_images(),key=lambda item:item[2]):
        if source=="openfield_bd":
            im,gt=capture(path,boxes)
            if len(gt)>=4: break
    else:raise ValueError("No eligible outdoor frame")
    ref=cpu_session()
    base=decode(ref.run(["output0"],{"images":prepare_rgb(np,im)})[0],512,512,threshold=.45)
    pred=YOLO(str(run/"fit/weights/best.pt")).predict(im,imgsz=512,conf=.45,iou=.45,agnostic_nms=True,max_det=512,device="cpu",verbose=False)[0].boxes
    cand=[dict(box=b,score=s) for b,s in zip(pred.xyxyn.cpu().tolist(),pred.conf.cpu().tolist())]
    canvas=Image.new("RGB",(1060,630),"#f4f5ef")
    draw=ImageDraw.Draw(canvas)
    font=ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf",19)
    title=ImageFont.truetype("C:/Windows/Fonts/segoeuib.ttf",23)
    for x,dets,name in [(12,base,"Bản đang dùng"),(536,cand,"Bản vừa huấn luyện")]:
        tile=im.copy(); pen=ImageDraw.Draw(tile);remaining=set(range(len(gt)))
        for det in sorted(dets,key=lambda r:-r["score"]):
            overlap,match=max(((iou(det["box"],gt[i]),i) for i in remaining),default=(0,-1))
            color="#ff5347"
            if overlap>=.5:
                remaining.remove(match);color="#3dff90"
            pen.rectangle([round(v*511) for v in det["box"]],outline=color,width=3)
        for i in remaining: pen.rectangle([round(v*511) for v in gt[i]],outline="#ffcd36",width=2)
        canvas.paste(tile,(x,54))
        draw.text((x,10),name,font=title,fill="#17372c")
        draw.text((x,570),f"Đếm {len(dets)}   ·   Nhãn gốc {len(gt)}   ·   Bỏ sót {len(remaining)}",font=font,fill="#17372c")
    draw.text((12,600),"Xanh: khớp quả   ·   Đỏ: đếm nhầm   ·   Vàng: quả bị bỏ sót   |   OF-Tomato-BD, Rahim & Rahman (CC BY 4.0)",font=font,fill="#324e44")
    canvas.save(run/"outdoor-example.png")
    print(id_,flush=True)


if __name__=="__main__":main()
