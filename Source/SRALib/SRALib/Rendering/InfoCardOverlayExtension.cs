using HarmonyLib;
using UnityEngine;
using Verse;

namespace SRA
{
    public sealed class InfoCardOverlayExtension : DefModExtension
    {
        [NoTranslate] public string texturePath;
        public float alpha = 1f;
        public Vector2 position = Vector2.zero;
        public Vector2 size = new Vector2(128f, 128f);

        [Unsaved] private Texture2D texture;
        [Unsaved] private string resolvedPath;

        internal void Draw(Rect inRect)
        {
            float opacity = Mathf.Clamp01(alpha);
            if (opacity <= 0f || string.IsNullOrWhiteSpace(texturePath))
                return;

            // Resolve on the GUI thread and avoid repeatedly looking up a missing texture.
            if (resolvedPath != texturePath)
            {
                resolvedPath = texturePath;
                texture = ContentFinder<Texture2D>.Get(texturePath);
            }
            if (texture == null)
                return;

            Vector2 drawSize = size.x > 0f && size.y > 0f ? size : new Vector2(128f, 128f);
            Rect rect = new Rect(inRect.position + position, drawSize);
            Color previous = GUI.color;
            try
            {
                GUI.color = new Color(1f, 1f, 1f, opacity);
                GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, true);
            }
            finally
            {
                GUI.color = previous;
            }
        }
    }

    [HarmonyPatch(typeof(Dialog_InfoCard), nameof(Dialog_InfoCard.DoWindowContents))]
    internal static class InfoCardOverlayPatch
    {
        private static void Postfix(Rect inRect, Thing ___thing, Def ___def)
        {
            if (Event.current.type == EventType.Repaint)
                (___thing?.def ?? ___def)?.GetModExtension<InfoCardOverlayExtension>()?.Draw(inRect);
        }
    }
}
