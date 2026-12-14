using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;

namespace SRA
{
    // 一个受击 Pawn 独占一个池中目标；所有屏障层和命中共用同一张未着色剪影。
    internal sealed class BarrierSilhouette
    {
        private BarrierSilhouettePool.Target target;
        private PawnRenderNode lastRoot;
        private Rot4 lastFacing;
        private PawnPosture lastPosture;
        private AnimationDef lastAnimation;
        private int lastCheck;
        private float lastOutset;
        private int lastSignature;
        internal float HalfSpan { get; private set; }

        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "drawRequests")]
        private static extern ref List<PawnGraphicDrawRequest> Requests(PawnRenderTree tree);
        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "oldParms")]
        private static extern ref PawnDrawParms PreviousDraw(PawnRenderTree tree);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GetDrawParms")]
        private static extern PawnDrawParms GetDrawParms(PawnRenderer renderer, Vector3 pos, float angle,
            Rot4 facing, RotDrawMode mode, PawnRenderFlags flags);

        private static float Measure(Pawn pawn, Rot4 facing, Vector3 pos, Quaternion inverse, float outset, out int signature)
        {
            var renderer = pawn.Drawer.renderer;
            var tree = renderer.renderTree;
            var requests = Requests(tree);
            var previous = PreviousDraw(tree);
            // 地图绘制之后通常能直接读取本帧的请求。若最近一次画的是 UI 肖像，不能
            // 使用其附件的位置和尺寸，需按地图缓存的参数重新准备一次局部变换。
            if (requests.Count == 0 || previous.Portrait || (previous.facing != facing && !pawn.Crawling))
            {
                renderer.EnsureGraphicsInitialized();
                var parms = GetDrawParms(renderer, Vector3.zero, 0f, facing, renderer.CurRotDrawMode,
                    PawnRenderFlags.Cache | PawnRenderFlags.DrawNow | PawnRenderFlags.Clothes | PawnRenderFlags.Headgear);
                tree.ParallelPreDraw(parms);
                previous = PreviousDraw(tree);
            }

            // 地图请求的矩阵已经含有世界坐标和卧倒旋转，缓存请求则已经是局部坐标。
            Vector3 offset = pawn.ageTracker.CurLifeStage.bodyDrawOffset;
            var toLocal = previous.Cache ? Matrix4x4.identity :
                Matrix4x4.TRS(offset - inverse * (pos + offset), inverse, Vector3.one);
            var hash = new HashCode();
            float extent = 0f;
            foreach (var request in requests)
            {
                if (request.mesh == null || request.material == null) continue;
                var transform = previous.Cache ? request.preDrawnComputedMatrix : toLocal * request.preDrawnComputedMatrix;
                extent = Mathf.Max(extent, HalfExtent(request.mesh.bounds, transform));
                // 只跟踪影响剪影的局部变化。量化消除移动时世界坐标相减的浮点误差。
                hash.Add(request.mesh);
                hash.Add(request.material.mainTexture);
                hash.Add(Mathf.RoundToInt(transform.m00 * 512f));
                hash.Add(Mathf.RoundToInt(transform.m02 * 512f));
                hash.Add(Mathf.RoundToInt(transform.m20 * 512f));
                hash.Add(Mathf.RoundToInt(transform.m22 * 512f));
                hash.Add(Mathf.RoundToInt(transform.m03 * 512f));
                hash.Add(Mathf.RoundToInt(transform.m23 * 512f));
            }
            signature = hash.ToHashCode();
            float required = extent + outset + 1f / 64f;
            return required <= 1f ? 1f : Mathf.Ceil(required * 4f) * 0.25f;
        }

        // 投影变换后的包围盒到 XZ。保留以 Pawn 为中心的对称取景，单侧附件也不会挤偏波心。
        internal static float HalfExtent(Bounds bounds, Matrix4x4 m)
        {
            Vector3 c = m.MultiplyPoint3x4(bounds.center);
            Vector3 e = bounds.extents;
            float x = Mathf.Abs(c.x) + Mathf.Abs(m.m00) * e.x + Mathf.Abs(m.m01) * e.y + Mathf.Abs(m.m02) * e.z;
            float z = Mathf.Abs(c.z) + Mathf.Abs(m.m20) * e.x + Mathf.Abs(m.m21) * e.y + Mathf.Abs(m.m22) * e.z;
            return Mathf.Max(x, z);
        }

        internal Material Get(BarrierSilhouettePool pool, Pawn pawn, Rot4 facing, PawnPosture posture,
            Vector3 pos, Quaternion inverse, float outset, int tick)
        {
            var tree = pawn.Drawer.renderer.renderTree;
            // 原版换装、图形失效会重建根节点。静态外观仅每 6 tick 复查一次未通知的附件变化；
            // 动画每 tick 最多检查一次，不随屏幕帧率或命中次数重复遍历渲染树。
            bool changed = target == null || !ReferenceEquals(lastRoot, tree.rootNode) ||
                lastFacing != facing || lastPosture != posture || lastAnimation != tree.currentAnimation ||
                !target.Texture.IsCreated();
            int interval = tree.currentAnimation == null ? 6 : 1;
            if (!changed && outset == lastOutset && tick - lastCheck < interval) return target.Material;

            float span = Measure(pawn, facing, pos, inverse, outset, out int signature);
            if (changed || HalfSpan != span || lastSignature != signature)
            {
                int pixels = BarrierSilhouettePool.SizeFor(span);
                // 同一轮受击只升档，不因动画在分档边缘来回切换纹理。
                if (target == null || target.Size < pixels)
                {
                    var replacement = pool.Rent(pixels);
                    if (target != null) pool.Return(target, tick);
                    target = replacement;
                }
                // 与原版地图图集一样不使用 Portrait 标志，保留附件的地图尺寸及偏移。
                Camera camera = Find.PawnCacheCamera;
                Rect previous = camera.rect;
                try
                {
                    if (!target.Texture.IsCreated()) target.Texture.Create();
                    camera.rect = new Rect(0f, 0f, 1f, 1f);
                    Find.PawnCacheRenderer.RenderPawn(pawn, target.Texture, Vector3.zero, 1f / span, 0f, facing, portrait: false);
                    HalfSpan = span;
                    lastSignature = signature;
                    lastRoot = tree.rootNode;
                    lastFacing = facing;
                    lastPosture = posture;
                    lastAnimation = tree.currentAnimation;
                }
                finally
                {
                    camera.rect = previous;
                }
            }
            lastCheck = tick;
            lastOutset = outset;
            return target.Material;
        }

        internal void Release(BarrierSilhouettePool pool, int tick)
        {
            if (target != null) pool.Return(target, tick);
            target = null;
            lastRoot = null;
            lastAnimation = null;
        }
    }
}
