using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;

namespace SRA
{
    public sealed class MapComponent_BarrierWaves : MapComponent
    {
        private const int MaxImpactsPerPawn = 20;
        private readonly record struct Impact(Vector3 Source, int Tick, float Strength, HediffCompProperties_SRABarrier Props);

        private sealed class PawnWaves
        {
            public readonly Impact[] Items = new Impact[MaxImpactsPerPawn];
            public int Count;
            private int lastPrune = -1;

            public void Prune(int tick)
            {
                if (lastPrune == tick) return;
                lastPrune = tick;
                int kept = 0;
                for (int i = 0; i < Count; i++)
                {
                    var hit = Items[i];
                    if (tick - hit.Tick < hit.Props.hitRipple.Lifetime) Items[kept++] = hit;
                }
                Count = kept;
            }
        }

        private readonly Dictionary<Pawn, PawnWaves> active = new(ReferenceEqualityComparer.Instance);
        private readonly List<Pawn> finished = new();

        public MapComponent_BarrierWaves(Map map) : base(map) { }

        internal void Hit(Pawn pawn, float angle, float fraction, HediffCompProperties_SRABarrier props)
        {
            int tick = Find.TickManager.TicksGame;
            if (!active.TryGetValue(pawn, out var waves)) active.Add(pawn, waves = new PawnWaves());
            waves.Prune(tick);
            if (waves.Count >= MaxImpactsPerPawn) return;
            Vector3 source = angle >= 0f ? -Vector3.forward.RotatedBy(angle) : Vector3.zero;
            waves.Items[waves.Count++] = new Impact(source, tick, Mathf.Sqrt(Mathf.Clamp01(fraction)), props);
        }

        public override void MapComponentUpdate()
        {
            if (active.Count == 0) return;
            if (map != Find.CurrentMap)
            {
                active.Clear();
                return;
            }
            int tick = Find.TickManager.TicksGame;
            foreach (var (pawn, waves) in active)
            {
                waves.Prune(tick);
                if (waves.Count == 0 || pawn.Map != map) finished.Add(pawn);
                else if (HediffComp_SRABarrier.CanShowBarrierVisuals(pawn)) Draw(pawn, waves, tick);
            }
            foreach (Pawn pawn in finished) active.Remove(pawn);
            finished.Clear();
        }

        // 复用原版绘制缓存帧的刷新、朝向和床位偏移，而不是另行生成角色肖像。
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GetBlitMeshUpdatedFrame")]
        private static extern Mesh GetFrame(PawnRenderer renderer, PawnTextureAtlasFrameSet frames, Rot4 facing, PawnDrawMode mode);
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GetBodyPos")]
        private static extern Vector3 GetBodyPos(PawnRenderer renderer, Vector3 loc, PawnPosture posture, out bool showBody);

        [StaticConstructorOnStartup]
        private static class Params
        {
            internal static readonly MaterialPropertyBlock Block = new();
            internal static readonly int Frame = Shader.PropertyToID("_Frame");
            internal static readonly int Hit = Shader.PropertyToID("_Hit");
            internal static readonly int Wave = Shader.PropertyToID("_Wave");
            internal static readonly int Shape = Shader.PropertyToID("_Shape");
            internal static readonly int Surface = Shader.PropertyToID("_Surface");
        }

        private static void Draw(Pawn pawn, PawnWaves waves, int tick)
        {
            if (!GlobalTextureAtlasManager.TryGetPawnFrameSet(pawn, out var frames, out _)) return;
            var renderer = pawn.Drawer.renderer;
            var posture = pawn.GetPosture();
            var facing = posture == PawnPosture.Standing || pawn.Crawling ? pawn.Rotation : renderer.LayingFacing();
            Vector3 pos = GetBodyPos(renderer, pawn.DrawPos, posture, out bool showBody);
            var mode = showBody ? PawnDrawMode.BodyAndHead : PawnDrawMode.HeadOnly;
            Mesh mesh = GetFrame(renderer, frames, facing, mode);
            var rect = frames.uvRects[frames.GetIndex(facing, mode)];
            Quaternion rotation = Quaternion.AngleAxis(renderer.BodyAngle(PawnRenderFlags.None), Vector3.up);
            Quaternion inverse = Quaternion.Inverse(rotation);
            var matrix = Matrix4x4.TRS(pos.SetToAltitude(AltitudeLayer.MoteOverhead), rotation, Vector3.one);
            var mat = MaterialPool.MatFrom(new MaterialRequest(frames.atlas, SRALib_DefOf.SRA_BarrierContactWave.Shader));
            Params.Block.SetVector(Params.Frame, new Vector4(rect.x, rect.y, rect.width, rect.height));
            // 同一 Pawn 的所有命中共用本帧剪影、坐标系和材质，只更新每次命中的参数。
            for (int i = 0; i < waves.Count; i++)
            {
                var hit = waves.Items[i];
                Vector3 source = inverse * hit.Source;
                float phase = (Gen.HashCombineInt(pawn.thingIDNumber, hit.Tick) & 1023) * (Mathf.PI / 512f);
                Params.Block.SetVector(Params.Hit, new Vector4(source.x, source.z, phase, hit.Strength));
                var ripple = hit.Props.hitRipple;
                Params.Block.SetVector(Params.Wave, new Vector4(tick - hit.Tick, ripple.waveTicks, ripple.layerIntervalTicks, ripple.flashTicks));
                Params.Block.SetVector(Params.Shape, new Vector4(ripple.coverage, ripple.edgeFade, ripple.shellOutset, ripple.layerCount));
                Params.Block.SetVector(Params.Surface, hit.Props.SurfaceTint);
                Graphics.DrawMesh(mesh, matrix, mat, 0, null, 0, Params.Block);
            }
        }
    }
}
