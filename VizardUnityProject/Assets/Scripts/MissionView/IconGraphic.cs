/*
 ISC License

 Copyright (c) 2026, Recep Suluker

 Permission to use, copy, modify, and/or distribute this software for any
 purpose with or without fee is hereby granted, provided that the above
 copyright notice and this permission notice appear in all copies.

 THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES
 WITH REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF
 MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR
 ANY SPECIAL, DIRECT, INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES
 WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN
 ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF
 OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THIS SOFTWARE.

 */
using UnityEngine;
using UnityEngine.UI;

namespace MissionView
{
    /// <summary>Small signs drawn from shapes, because the text fonts do not have them.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class IconGraphic : MaskableGraphic
    {
        public enum Kind { Play, Pause, Previous, Next, Corners, Circle }

        private Kind kind;

        public static IconGraphic Create(RectTransform rect, Kind kind, Color color)
        {
            IconGraphic icon = rect.gameObject.AddComponent<IconGraphic>();
            icon.kind = kind;
            icon.color = color;
            icon.raycastTarget = false;
            return icon;
        }

        public Kind Sign
        {
            set
            {
                if (kind != value)
                {
                    kind = value;
                    SetVerticesDirty();
                }
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            switch (kind)
            {
                case Kind.Play:
                    Triangle(mesh, 0.18f, 0.98f, false);
                    break;
                case Kind.Pause:
                    Box(mesh, 0.16f, 0.05f, 0.4f, 0.95f);
                    Box(mesh, 0.6f, 0.05f, 0.84f, 0.95f);
                    break;
                case Kind.Next:
                    Triangle(mesh, 0.05f, 0.75f, false);
                    Box(mesh, 0.78f, 0.05f, 0.95f, 0.95f);
                    break;
                case Kind.Previous:
                    Triangle(mesh, 0.25f, 0.95f, true);
                    Box(mesh, 0.05f, 0.05f, 0.22f, 0.95f);
                    break;
                case Kind.Corners:
                    const float thick = 0.13f, arm = 0.36f;
                    foreach (int x in new[] {0, 1})
                    {
                        foreach (int y in new[] {0, 1})
                        {
                            float left = x == 0 ? 0 : 1 - arm, low = y == 0 ? 0 : 1 - thick;
                            Box(mesh, left, low, left + arm, low + thick);
                            left = x == 0 ? 0 : 1 - thick;
                            low = y == 0 ? 0 : 1 - arm;
                            Box(mesh, left, low, left + thick, low + arm);
                        }
                    }

                    break;
                default:
                    Disc(mesh);
                    break;
            }
        }

        private void Corner(VertexHelper mesh, float x, float y)
        {
            Rect area = rectTransform.rect;
            mesh.AddVert(new Vector3(area.xMin + x * area.width, area.yMin + y * area.height), color, Vector2.zero);
        }

        private void Box(VertexHelper mesh, float left, float low, float right, float high)
        {
            int first = mesh.currentVertCount;
            Corner(mesh, left, low);
            Corner(mesh, left, high);
            Corner(mesh, right, high);
            Corner(mesh, right, low);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }

        private void Triangle(VertexHelper mesh, float left, float right, bool backwards)
        {
            int first = mesh.currentVertCount;
            float foot = backwards ? right : left, tip = backwards ? left : right;
            Corner(mesh, foot, 0.04f);
            Corner(mesh, foot, 0.96f);
            Corner(mesh, tip, 0.5f);
            mesh.AddTriangle(first, first + 1, first + 2);
        }

        /// <summary>A disc whose edge fades over one unit, so that it looks round.</summary>
        private void Disc(VertexHelper mesh)
        {
            const int count = 40;
            Rect area = rectTransform.rect;
            float radius = Mathf.Min(area.width, area.height) / 2;
            Color clear = color;
            clear.a = 0;
            mesh.AddVert(area.center, color, Vector2.zero);
            for (int i = 0; i <= count; i++)
            {
                Vector2 way = new Vector2(Mathf.Cos(2 * Mathf.PI * i / count), Mathf.Sin(2 * Mathf.PI * i / count));
                mesh.AddVert(area.center + way * Mathf.Max(radius - 0.8f, 0), color, Vector2.zero);
                mesh.AddVert(area.center + way * radius, clear, Vector2.zero);
            }

            for (int i = 0; i < count; i++)
            {
                int p = 1 + 2 * i;
                mesh.AddTriangle(0, p + 2, p);
                mesh.AddTriangle(p, p + 2, p + 3);
                mesh.AddTriangle(p, p + 3, p + 1);
            }
        }
    }
}
