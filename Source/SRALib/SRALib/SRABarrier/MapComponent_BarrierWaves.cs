using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace SRA
{
    public sealed class MapComponent_BarrierWaves : MapComponent, System.IDisposable
    {
        private const int MaxImpactsPerPawn = 20;
        private const int KeepWarmTicks = 300;
        private readonly record struct Impact(Vector3 Source, int Tick, float Strength, float Phase, HediffCompProperties_SRABarrier Props);

        private sealed class PawnWaves
        {
            public readonly Impact[] Items = new Impact[MaxImpactsPerPawn];
            public int Count;
            public readonly BarrierSilhouette Silhouette = new();
            public float MaxOutset;
            public int ReleaseTick;
            private int lastPrune = -1;

            public void Prune(int tick)
            {
                if (Count == 0 || lastPrune == tick) return;
                lastPrune = tick;
                int kept = 0;
                MaxOutset = 0f;
                for (int i = 0; i < Count; i++)
                {
                    var hit = Items[i];
                    if (tick - hit.Tick >= hit.Props.hitRipple.Lifetime) continue;
                    Items[kept++] = hit;
                    MaxOutset = Mathf.Max(MaxOutset, hit.Props.hitRipple.shellOutset);
                }
                if (kept == 0) ReleaseTick = tick + KeepWarmTicks;
                Count = kept;
            }
        }

        private readonly Dictionary<Pawn, PawnWaves> active = new(ReferenceEqualityComparer.Instance);
        private readonly List<Pawn> finished = new();
        private readonly BarrierSilhouettePool pool = new();

        public MapComponent_BarrierWaves(Map map) : base(map) { }

        internal void Hit(Pawn pawn, float angle, float fraction, HediffCompProperties_SRABarrier props)
        {
            int tick = Find.TickManager.TicksGame;
            if (!active.TryGetValue(pawn, out var waves)) active.Add(pawn, waves = new PawnWaves());
            waves.Prune(tick);
            if (waves.Count >= MaxImpactsPerPawn) return;
            Vector3 source = angle >= 0f ? -Vector3.forward.RotatedBy(angle) : Vector3.zero;
            float phase = (Gen.HashCombineInt(pawn.thingIDNumber, tick) & 1023) * (Mathf.PI / 512f);
            waves.Items[waves.Count++] = new Impact(source, tick, Mathf.Sqrt(Mathf.Clamp01(fraction)), phase, props);
            waves.MaxOutset = Mathf.Max(waves.MaxOutset, props.hitRipple.shellOutset);
        }

        public override void MapComponentUpdate()
        {
            if (active.Count == 0 && !pool.HasIdle) return;
            if (map != Find.CurrentMap)
            {
                ClearWaves();
                return;
            }
            int tick = Find.TickManager.TicksGame;
            pool.Trim(tick);
            if (active.Count == 0) return;
            bool drawingMap = WorldRendererUtility.DrawingMap;
            foreach (var (pawn, waves) in active)
            {
                waves.Prune(tick);
                if (pawn.Map != map || pawn.Dead) finished.Add(pawn);
                else if (waves.Count == 0)
                {
                    if (tick >= waves.ReleaseTick) finished.Add(pawn);
                }
                else if (drawingMap && HediffComp_SRABarrier.CanShowBarrierVisuals(pawn)) Draw(pawn, waves, tick);
            }
            foreach (Pawn pawn in finished)
            {
                if (active.Remove(pawn, out var waves)) waves.Silhouette.Release(pool, tick);
            }
            finished.Clear();
        }

        private void ClearWaves()
        {
            foreach (var waves in active.Values) waves.Silhouette.Release(pool, 0);
            pool.Dispose();
            active.Clear();
            finished.Clear();
        }

        public void Dispose() => ClearWaves();

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GetBodyPos")]
        private static extern Vector3 GetBodyPos(PawnRenderer renderer, Vector3 loc, PawnPosture posture, out bool showBody);

        [StaticConstructorOnStartup]
        private static class Params
        {
            internal static readonly MaterialPropertyBlock Block = new();
            internal static readonly int Hit = Shader.PropertyToID("_Hit");
            internal static readonly int Wave = Shader.PropertyToID("_Wave");
            internal static readonly int Shape = Shader.PropertyToID("_Shape");
            internal static readonly int Surface = Shader.PropertyToID("_Surface");
        }

        private void Draw(Pawn pawn, PawnWaves waves, int tick)
        {
            var renderer = pawn.Drawer.renderer;
            var posture = pawn.GetPosture();
            var facing = posture == PawnPosture.Standing || pawn.Crawling ? pawn.Rotation : renderer.LayingFacing();
            Vector3 pos = GetBodyPos(renderer, pawn.DrawPos, posture, out _);
            Quaternion rotation = Quaternion.AngleAxis(renderer.BodyAngle(PawnRenderFlags.None), Vector3.up);
            Quaternion inverse = Quaternion.Inverse(rotation);
            Material mat = waves.Silhouette.Get(pool, pawn, facing, posture, pos, inverse, waves.MaxOutset, tick);
            float halfSpan = waves.Silhouette.HalfSpan;
            var matrix = Matrix4x4.TRS(pos.SetToAltitude(AltitudeLayer.MoteOverhead), rotation, new Vector3(halfSpan, 1f, halfSpan));
            // 同一 Pawn 的所有命中共用本帧剪影、坐标系和材质，只更新每次命中的参数。
            for (int i = 0; i < waves.Count; i++)
            {
                var hit = waves.Items[i];
                Vector3 source = inverse * hit.Source;
                Params.Block.SetVector(Params.Hit, new Vector4(source.x, source.z, hit.Phase, hit.Strength));
                var ripple = hit.Props.hitRipple;
                Params.Block.SetVector(Params.Wave, new Vector4(tick - hit.Tick, ripple.waveTicks, ripple.layerIntervalTicks, ripple.flashTicks));
                Params.Block.SetVector(Params.Shape, new Vector4(ripple.coverage, ripple.edgeFade, ripple.shellOutset / halfSpan, ripple.layerCount));
                Params.Block.SetVector(Params.Surface, hit.Props.SurfaceTint);
                Graphics.DrawMesh(MeshPool.plane20, matrix, mat, 0, null, 0, Params.Block);
            }
        }
    }
}
