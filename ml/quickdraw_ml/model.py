"""
CNN nhỏ cho ảnh 28x28 (chạy nhanh trên điện thoại, ~0.4M tham số):
  [Conv3x3(32) → BN → ReLU → MaxPool2]  28 → 14
  [Conv3x3(64) → BN → ReLU → MaxPool2]  14 → 7
  [Conv3x3(128) → BN → ReLU → MaxPool2]  7 → 3
  Flatten(1152) → Linear(256) → ReLU → Dropout(0.3) → Linear(số lớp)
Khi xuất ONNX được bọc thêm Softmax để trả về xác suất.
"""
import torch
from torch import nn


class SketchCNN(nn.Module):
    def __init__(self, num_classes):
        super().__init__()

        def block(cin, cout):
            return nn.Sequential(nn.Conv2d(cin, cout, 3, padding=1), nn.BatchNorm2d(cout), nn.ReLU(inplace=True), nn.MaxPool2d(2))

        self.features = nn.Sequential(block(1, 32), block(32, 64), block(64, 128))
        self.head = nn.Sequential(nn.Flatten(), nn.Linear(128 * 3 * 3, 256), nn.ReLU(inplace=True), nn.Dropout(0.3),
                                  nn.Linear(256, num_classes))

    def forward(self, x):
        return self.head(self.features(x))


class WithSoftmax(nn.Module):
    def __init__(self, net):
        super().__init__()
        self.net = net

    def forward(self, x):
        return torch.softmax(self.net(x), dim=1)
