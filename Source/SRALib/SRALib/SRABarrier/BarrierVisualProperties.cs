using UnityEngine;
using Verse;

namespace SRA
{
    public sealed class BarrierRippleProperties
    {
        public float coverage = 0.70f;       // 剪影面积比例，而非半径比例。
        public float edgeFade = 0.25f;       // 渐隐带占局部半径的比例。
        public float shellOutset = 0.055f;   // 剪影外扩格数。
        public int layerCount = 3;
        public float waveTicks = 13f;        // 每层波纹持续时长。
        public float layerIntervalTicks = 2.5f;
        public float flashTicks = 3.5f;      // 0 关闭命中闪光。

        internal float Lifetime => Mathf.Max(flashTicks, waveTicks + (layerCount - 1) * layerIntervalTicks);
        internal bool Valid => coverage is >= 0f and <= 1f && edgeFade is >= 0f and <= 1f &&
            shellOutset is >= 0f and <= 1f && layerCount is >= 1 and <= 8 &&
            waveTicks > 0f && layerIntervalTicks >= 0f && flashTicks >= 0f && float.IsFinite(Lifetime);
    }

    public sealed class BarrierShardEmission
    {
        public int countPerFan = 2;          // 左侧、后方、右侧各生成这么多片。
        public float fanAngle = 72f;         // 侧扇区相对于后方的夹角，单位为度。
        public float spreadAngle = 12f;      // 每片角度在扇区中心左右浮动的最大角度。
        public float spawnOffset = 0.26f;    // 初始位置距角色中心的格数，随体型缩放。
        public FloatRange scale = new(0.44f, 0.76f);
        public FloatRange speed = new(4.6f, 7.6f);
        public FloatRange rotationSpeed = new(100f, 280f);

        internal bool Valid => countPerFan is >= 0 and <= 32 && fanAngle is >= 0f and <= 180f &&
            spreadAngle is >= 0f and <= 180f && spawnOffset >= 0f && float.IsFinite(spawnOffset) &&
            ValidRange(scale) && ValidRange(speed) && ValidRange(rotationSpeed);
        private static bool ValidRange(FloatRange r) => r.min >= 0f && r.max >= r.min && float.IsFinite(r.max);
    }
}
