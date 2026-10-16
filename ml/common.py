"""Shared contract, image loading, seeds, model and tensor transformations."""
import csv
import hashlib
import json
import os
import random
import sys
from pathlib import Path

import numpy as np
import torch
from PIL import Image
from torch import nn
from torch.utils.data import Dataset
from torchvision import models, transforms as T

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")

ROOT = Path(__file__).resolve().parent
REPO = ROOT.parent
LABELS = json.loads((REPO / "docs/contracts/labels.json").read_text())
PREPROCESS = dict(resize=256, center_crop=224, color="RGB",
                  mean=[.485, .456, .406], std=[.229, .224, .225], layout="NCHW")


def save_json(path, value):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, indent=2, ensure_ascii=False), encoding="utf-8")


def seed_all(seed):
    os.environ["CUBLAS_WORKSPACE_CONFIG"] = ":4096:8"
    random.seed(seed)
    np.random.seed(seed)
    torch.manual_seed(seed)
    torch.cuda.manual_seed_all(seed)
    torch.backends.cudnn.benchmark = False
    torch.backends.cudnn.deterministic = True
    torch.use_deterministic_algorithms(True)


def inference_transform():
    return T.Compose([T.Resize(256), T.CenterCrop(224), T.ToTensor(),
                      T.Normalize(PREPROCESS["mean"], PREPROCESS["std"])])


class BackgroundReplace:
    """Optional green-leaf mask. Disabled unless real background directory is supplied."""
    def __init__(self, directory):
        self.paths = sorted(Path(directory).glob("*.jpg"))
        if not self.paths:
            raise ValueError("Background replacement needs real background JPGs")

    def __call__(self, image):
        if random.random() > .5:
            return image
        x = np.asarray(image)
        mask = ((x[..., 1].astype(float) > x[..., 0] * 1.05) &
                (x[..., 1].astype(float) > x[..., 2] * 1.05))
        # Conservative: avoid discarding brown diseased leaves with little green.
        if not .15 < mask.mean() < .85:
            return image
        with Image.open(random.choice(self.paths)) as background:
            bg = np.array(background.convert("RGB").resize(image.size))
        return Image.fromarray(np.where(mask[..., None], x, bg).astype(np.uint8))


def training_transform(config):
    robust = config["augmentation"] == "robust"
    ops = []
    if config.get("background_dir"):
        ops.append(BackgroundReplace(config["background_dir"]))
    ops += [T.RandomResizedCrop(224, scale=(.4 if robust else .8, 1.)), T.RandomHorizontalFlip()]
    if robust:
        ops += [T.RandomRotation(25), T.ColorJitter(.3, .3, .3, .08),
                T.RandomApply([T.GaussianBlur(5, sigma=(.1, 2.))], p=.3)]
    ops += [T.ToTensor(), T.Normalize(PREPROCESS["mean"], PREPROCESS["std"])]
    if robust:
        ops += [T.RandomErasing(p=.25, scale=(.02, .15))]
    return T.Compose(ops)


def make_model(pretrained=False):
    model = models.mobilenet_v3_large(
        weights=models.MobileNet_V3_Large_Weights.IMAGENET1K_V1 if pretrained else None)
    model.classifier[-1] = nn.Linear(model.classifier[-1].in_features, len(LABELS))
    return model


class Images(Dataset):
    def __init__(self, rows, transform):
        self.rows, self.transform = rows, transform

    def __len__(self):
        return len(self.rows)

    def __getitem__(self, i):
        row = self.rows[i]
        with Image.open(ROOT / row["path"]) as image:
            x = self.transform(image.convert("RGB"))
        return x, LABELS.index(row["label"])


def read_split(name):
    with (ROOT / "data/splits" / f"{name}.csv").open(newline="", encoding="utf-8") as f:
        return list(csv.DictReader(f))


def sha256(path):
    with Path(path).open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def load_model(checkpoint):
    state = torch.load(checkpoint, map_location="cpu", weights_only=False)
    if state["labels"] != LABELS:
        raise ValueError("Checkpoint label order differs from contract")
    model = make_model()
    model.load_state_dict(state["model"])
    return model.eval(), state
