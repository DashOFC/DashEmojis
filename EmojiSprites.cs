using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace EmojiMod
{
    internal static class EmojiSprites
    {
        private static Sprite[] _icons;
        private static Sprite _circle;

        public static Sprite Get(int index)
        {
            if (_icons == null) _icons = new Sprite[EmojiIconData.Data.Length];
            if (_icons[index] == null) _icons[index] = Build(index);
            return _icons[index];
        }

        // Todos os sprites tem 1 unidade de largura; o tamanho real e definido pela escala do objeto
        private static Sprite Build(int index)
        {
            byte[] gz = System.Convert.FromBase64String(EmojiIconData.Data[index]);
            byte[] raw;
            using (var ms = new MemoryStream(gz))
            using (var gs = new GZipStream(ms, CompressionMode.Decompress))
            using (var outMs = new MemoryStream())
            {
                gs.CopyTo(outMs);
                raw = outMs.ToArray();
            }

            int s = EmojiIconData.Size;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.LoadRawTextureData(raw);
            tex.Apply();
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(tex);

            var sprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(sprite);
            return sprite;
        }

        // Circulo claro e translucido que fica atras da roda
        public static Sprite Circle()
        {
            if (_circle != null) return _circle;

            const int s = 128;
            var raw = new byte[s * s * 4];
            float c = (s - 1) / 2f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float a = d <= 0.96f ? 1f : Mathf.Clamp01((1f - d) / 0.04f);
                    int i = (y * s + x) * 4;
                    raw[i] = 232; raw[i + 1] = 237; raw[i + 2] = 250;
                    raw[i + 3] = (byte)(a * 150f);
                }
            }

            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.LoadRawTextureData(raw);
            tex.Apply();
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(tex);

            _circle = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
            _circle.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(_circle);
            return _circle;
        }
    }
}
