using UnityEngine;
using Verse;

namespace SRA
{
    public sealed class FleckSystem_BarrierShards : FleckSystemThrown
    {
        private uint nextShape;

        public FleckSystem_BarrierShards(FleckManager parent) : base(parent) { }

        public override void CreateFleck(FleckCreationData data)
        {
            Vector3 scale = data.exactScale ?? new Vector3(data.scale, 1f, data.scale);
            // 模型是 XZ 平面，Y 缩放不影响几何。用这个实例通道传递种子，既不占用 RGBA，
            // 也不需要为每片创建 Mesh 或属性块。XML 收缩曲线只作用于 XZ。
            scale.y = 1f + ((++nextShape & 0x7fffffu) / 8388608f);
            data.exactScale = scale;
            base.CreateFleck(data);
        }
    }

    [StaticConstructorOnStartup]
    public sealed class Graphic_BarrierShard : Graphic_Fleck
    {
        private static readonly Mesh fan = MakeFan();

        public override void Init(GraphicRequest req)
        {
            data = req.graphicData;
            color = req.color;
            drawSize = req.drawSize;
            mat = MaterialPool.MatFrom(new MaterialRequest(req.shader)
            {
                renderQueue = req.renderQueue,
                shaderParameters = req.shaderParameters
            });
        }

        public override void TryInsertIntoAtlas(TextureAtlasGroup groupKey) { }

        public override void DrawFleck(FleckDrawData draw, DrawBatch batch)
        {
            Color tint = draw.overrideColor ?? (color * draw.color);
            if (!draw.overrideColor.HasValue) tint.a *= draw.alpha;
            if (tint.a <= 0f)
            {
                if (draw.propertyBlock != null) batch.ReturnPropertyBlock(draw.propertyBlock);
                return;
            }
            Vector3 scale = draw.scale;
            scale.x *= drawSize.x;
            scale.z *= drawSize.y;
            var matrix = Matrix4x4.TRS(draw.pos, Quaternion.AngleAxis(draw.rotation, Vector3.up), scale);
            batch.DrawMesh(fan, matrix, mat, draw.drawLayer, tint, data.renderInstanced, draw.propertyBlock);
        }

        private static Mesh MakeFan()
        {
            // 六个独立三角面共享一个模板。UV.x 标记角点（-1 为中心），UV.y 标记切面。
            // 实际顶点由着色器生成；模板顶点给 CPU 裁剪提供覆盖全部形状的包围盒。
            var vertices = new Vector3[18];
            var uv = new Vector2[18];
            var indices = new int[18];
            for (int i = 0; i < 6; ++i)
            {
                int j = i * 3;
                vertices[j + 1] = Vector3.forward.RotatedBy(i * 60f) * 0.5f;
                vertices[j + 2] = Vector3.forward.RotatedBy((i + 1) * 60f) * 0.5f;
                uv[j] = new Vector2(-1, i);
                uv[j + 1] = new Vector2(i, i);
                uv[j + 2] = new Vector2(i + 1, i);
                indices[j] = j;
                indices[j + 1] = j + 1;
                indices[j + 2] = j + 2;
            }
            return new Mesh { name = "SRA_BarrierShardFan", vertices = vertices, uv = uv, triangles = indices,
                bounds = new Bounds(Vector3.zero, new Vector3(1f, 0.01f, 1f)) };
        }
    }
}
