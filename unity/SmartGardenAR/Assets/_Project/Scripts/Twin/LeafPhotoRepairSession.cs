using System.Collections.Generic;
using UnityEngine;

namespace SmartGarden.Twin
{
    // Only for a fresh cutout whose transparent RGB was retained by TryExtract.
    // Does not own the texture. Undo stores region deltas, never copies of the whole image.
    public sealed class LeafPhotoRepairSession
    {
        sealed class Delta { public int[] Indices; public byte[] Alpha; }
        readonly Texture2D texture;
        readonly List<Delta> undo = new List<Delta>();
        public int UndoCount => undo.Count;
        public LeafPhotoRepairSession(Texture2D source) { texture = source; }
        public void Clear() => undo.Clear();
        public bool TryRestore(Vector2 normalized, out string message)
        {
            message = "Chạm một vùng trong suốt kín bên trong lá.";
            if (!texture || normalized.x < 0 || normalized.x >= 1 || normalized.y < 0 || normalized.y >= 1) return false;
            int w = texture.width, h = texture.height;
            var pixels = texture.GetPixels32();
            int start = Mathf.FloorToInt(normalized.y * h) * w + Mathf.FloorToInt(normalized.x * w);
            if (pixels[start].a != 0) return false;
            var seen = new bool[pixels.Length]; var queue = new int[pixels.Length];
            int head = 0, tail = 0; bool exterior = false; queue[tail++] = start; seen[start] = true;
            while (head < tail)
            {
                int i = queue[head++], x = i % w, y = i / w;
                if (x == 0 || y == 0 || x == w - 1 || y == h - 1) exterior = true;
                void Visit(int n) { if (pixels[n].a == 0 && !seen[n]) { seen[n] = true; queue[tail++] = n; } }
                if (x > 0) Visit(i - 1); if (x + 1 < w) Visit(i + 1); if (y > 0) Visit(i - w); if (y + 1 < h) Visit(i + w);
            }
            if (exterior) { message = "Vùng này nối với nền ngoài lá. Chỉ khôi phục vùng kín; đổi nền và chụp lại nếu chưa rõ."; return false; }
            var delta = new Delta { Indices = new int[tail], Alpha = new byte[tail] };
            for (int j = 0; j < tail; j++) { int i = queue[j]; delta.Indices[j] = i; delta.Alpha[j] = pixels[i].a; pixels[i].a = 255; }
            if (undo.Count == 8) undo.RemoveAt(0);
            undo.Add(delta); texture.SetPixels32(pixels); texture.Apply(false, false);
            message = "Đã khôi phục vùng bạn chọn. Có thể hoàn tác tối đa 8 vùng gần nhất; đây là sửa tay.";
            return true;
        }
        public bool Undo()
        {
            if (!texture || undo.Count == 0) return false;
            var delta = undo[undo.Count - 1]; undo.RemoveAt(undo.Count - 1);
            var pixels = texture.GetPixels32();
            for (int j = 0; j < delta.Indices.Length; j++) pixels[delta.Indices[j]].a = delta.Alpha[j];
            texture.SetPixels32(pixels); texture.Apply(false, false); return true;
        }
        // The owner rotates the texture using Array.Reverse; preserve undo in the rotated frame.
        public void Rotated180()
        {
            if (!texture) return;
            int last = texture.width * texture.height - 1;
            foreach (var delta in undo) for (int j = 0; j < delta.Indices.Length; j++) delta.Indices[j] = last - delta.Indices[j];
        }
    }
}
