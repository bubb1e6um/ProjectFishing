using UnityEngine;
using UnityEngine.UI;

namespace Lochness.Dialogue
{
    /// <summary>
    /// Typewriter for a legacy uGUI <see cref="Text"/>: the whole string is laid out once and only the first
    /// <see cref="VisibleCharacters"/> glyphs are drawn (the rest get alpha 0). Words don't jump between lines
    /// while typing and nothing is allocated per character.
    /// Put it ABOVE Shadow / Outline on the same object so they hide the same glyphs. Rich text is not supported.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public class TextReveal : BaseMeshEffect
    {
        private int _visible = int.MaxValue;

        /// <summary>Characters of the string (spaces and line breaks included) that are visible.</summary>
        public int VisibleCharacters
        {
            get => _visible;
            set
            {
                if (value == _visible) return;
                _visible = value;
                if (graphic != null) graphic.SetVerticesDirty();
            }
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || graphic is not Text text) return;
            string s = text.text;
            if (string.IsNullOrEmpty(s) || _visible >= s.Length) return;

            int quads = vh.currentVertCount / 4;
            int visibleQuads;
            if (quads >= s.Length)
            {
                // Every character has a quad (older behaviour).
                visibleQuads = Mathf.Max(0, _visible);
            }
            else
            {
                // Whitespace generates no geometry: count only visible non-whitespace characters.
                visibleQuads = 0;
                for (int i = 0; i < _visible && i < s.Length; i++)
                    if (!char.IsWhiteSpace(s[i])) visibleQuads++;
            }

            UIVertex v = default;
            for (int i = visibleQuads * 4; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                v.color.a = 0;
                vh.SetUIVertex(v, i);
            }
        }
    }
}
