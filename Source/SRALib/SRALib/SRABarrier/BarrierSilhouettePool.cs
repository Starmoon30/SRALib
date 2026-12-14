using System;
using System.Collections.Generic;
using UnityEngine;

namespace SRA
{
    // 池只保存空闲的渲染目标，不保留 Pawn、渲染节点或命中记录。
    internal sealed class BarrierSilhouettePool : IDisposable
    {
        private const int MaxIdleTargets = 16;
        private const int MaxIdlePixels = 1024 * 1024;
        private const int IdleTicks = 600;
        private readonly List<Target> idle = new(MaxIdleTargets);
        private int idlePixels;
        private int nextExpiry;

        internal sealed class Target
        {
            internal readonly int Size;
            internal readonly RenderTexture Texture;
            internal readonly Material Material;
            internal int Expires;

            internal Target(int size)
            {
                Size = size;
                Texture = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32)
                {
                    name = "SRA_BarrierSilhouette", useMipMap = false, filterMode = FilterMode.Bilinear
                };
                // 不将临时渲染目标注册到全局 MaterialPool。
                Material = new Material(SRALib_DefOf.SRA_BarrierContactWave.Shader) { mainTexture = Texture };
            }

            internal void Destroy()
            {
                UnityEngine.Object.Destroy(Material);
                UnityEngine.Object.Destroy(Texture);
            }
        }

        internal bool HasIdle => idle.Count > 0;

        // 每格约 64 像素，超大角色只限制纹理分辨率，不截断世界坐标中的取景范围。
        internal static int SizeFor(float halfSpan) => halfSpan <= 1f ? 128 : halfSpan <= 2f ? 256 : 512;

        internal Target Rent(int size)
        {
            for (int i = idle.Count - 1; i >= 0; i--)
            {
                if (idle[i].Size == size) return RemoveAt(i);
            }
            return new Target(size);
        }

        internal void Return(Target target, int tick)
        {
            int pixels = target.Size * target.Size;
            if (idle.Count >= MaxIdleTargets || idlePixels + pixels > MaxIdlePixels)
            {
                target.Destroy();
                return;
            }
            target.Expires = tick + IdleTicks;
            if (idle.Count == 0) nextExpiry = target.Expires;
            idle.Add(target);
            idlePixels += pixels;
        }

        internal void Trim(int tick)
        {
            if (idle.Count == 0 || tick < nextExpiry) return;
            nextExpiry = int.MaxValue;
            for (int i = idle.Count - 1; i >= 0; i--)
            {
                if (tick >= idle[i].Expires) RemoveAt(i).Destroy();
                else nextExpiry = Math.Min(nextExpiry, idle[i].Expires);
            }
        }

        private Target RemoveAt(int index)
        {
            Target target = idle[index];
            idlePixels -= target.Size * target.Size;
            idle[index] = idle[idle.Count - 1];
            idle.RemoveAt(idle.Count - 1);
            return target;
        }

        public void Dispose()
        {
            foreach (var target in idle) target.Destroy();
            idle.Clear();
            idlePixels = 0;
        }
    }
}
