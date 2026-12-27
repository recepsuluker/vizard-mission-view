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
using System;
using System.Collections.Generic;
using UnityEngine;

namespace MissionView
{
    /// <summary>
    /// A detailed satellite in place of Vizard's block model: foil-covered bus, solar wings, dish antenna, telescope,
    /// star trackers, radiators and engines. Built from code, in meters, about as large as the model it replaces.
    /// It is only a picture: its parts say nothing about the simulated spacecraft.
    /// </summary>
    public static class CraftModel
    {
        private const float HalfWidth = 0.75f, HalfHeight = 0.95f;
        private static Dictionary<string, Material> materials;

        /// <summary>Replaces the default model of every spacecraft for which the script chose none.</summary>
        public static void ReplaceDefaults()
        {
            GameObject model = null;
            foreach (GameObject craft in SpacecraftStateUtilities.ParentSpacecraftList)
            {
                SpacecraftController controller = craft.GetComponent<SpacecraftController>();
                VizProtobufferMessage.VizMessage.Types.Spacecraft first =
                    MessageList.FirstMessage.Spacecraft[controller.spacecraftIndex];
                bool isDefault = first.ModelDictionaryKey == "" && first.LogoTexture == "" &&
                                 controller.spacecraftModel.transform.Find("BSKLogo") != null;
                if (!isDefault)
                {
                    continue;
                }

                model = model == null ? Build() : UnityEngine.Object.Instantiate(model);
                model.name = controller.spacecraftName + "SpacecraftModel";
                model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                model.transform.localScale = Vector3.one;
                controller.ReplaceSpacecraftModelAndUpdate(model);
                model = controller.spacecraftModel;
            }
        }

        public static GameObject Build()
        {
            if (materials == null || materials["gold"] == null)
            {
                MakeMaterials();
            }

            Shape shape = new Shape();
            Bus(shape);
            Wing(shape, 1);
            Wing(shape, -1);
            Dish(shape);
            Telescope(shape);
            Engines(shape);
            Details(shape);
            GameObject model = new GameObject("Mission View spacecraft") {layer = 11};
            shape.AddTo(model.transform, materials);
            return model;
        }

        private static void Bus(Shape s)
        {
            const float w = HalfWidth, h = HalfHeight;
            s.Box("gold", new Vector3(0, 0, 0), new Vector3(2 * w, 2 * h, 2 * w), Quaternion.identity, 1.1f);
            s.Box("frame", new Vector3(0, h + 0.02f, 0), new Vector3(1.58f, 0.04f, 1.58f));
            s.Box("frame", new Vector3(0, -h - 0.02f, 0), new Vector3(1.58f, 0.04f, 1.58f));
            foreach (int x in new[] {-1, 1})
            {
                foreach (int z in new[] {-1, 1})
                {
                    s.Box("frame", new Vector3(x * w, 0, z * w), new Vector3(0.05f, 2 * h, 0.05f));
                }
            }

            // Tape over the seams of the foil
            foreach (float y in new[] {-0.32f, 0.34f})
            {
                s.Box("tape", new Vector3(0, y, 0), new Vector3(2 * w + 0.012f, 0.022f, 2 * w + 0.012f));
            }

            // Radiators of small mirrors, in a frame
            s.Box("frame", new Vector3(0, 0.02f, w + 0.012f), new Vector3(1.2f, 1.5f, 0.024f));
            s.Panel("radiator", new Vector3(0, 0.02f, w + 0.026f), Vector3.right * 1.12f, Vector3.up * 1.42f, Vector3.forward);
            foreach (int x in new[] {-1, 1})
            {
                s.Box("frame", new Vector3(x * (w + 0.01f), -0.58f, 0.18f), new Vector3(0.02f, 0.5f, 0.86f));
                s.Panel("radiator", new Vector3(x * (w + 0.022f), -0.58f, 0.18f), Vector3.forward * 0.8f, Vector3.up * 0.44f,
                    Vector3.right * x);
            }
        }

        private static void Wing(Shape s, int side)
        {
            const float root = 1.42f, width = 0.86f, height = 1.62f, gap = 0.035f;
            Vector3 X(float x, float y, float z = 0) => new Vector3(side * x, y, z);

            // Drive that turns the wing, and the yoke that holds it
            s.Turn("dark", X(HalfWidth, 0), X(HalfWidth + 0.13f, 0), 0.13f, 0.13f);
            s.Turn("frame", X(HalfWidth + 0.13f, 0), X(HalfWidth + 0.2f, 0), 0.085f, 0.085f);
            foreach (int up in new[] {-1, 1})
            {
                s.Turn("frame", X(HalfWidth + 0.17f, up * 0.03f), X(root, up * 0.52f), 0.02f, 0.02f);
            }

            s.Turn("frame", X(root, -0.7f), X(root, 0.7f), 0.022f, 0.022f);
            for (int i = 0; i < 3; i++)
            {
                float middle = root + gap + width / 2 + i * (width + gap);
                s.Box("carbon", X(middle, 0), new Vector3(width, height, 0.03f));
                s.Panel("cells", X(middle, 0, -0.0165f), Vector3.right * (width - 0.03f), Vector3.up * (height - 0.03f),
                    Vector3.back);
                // The back: a light sheet with stiffeners and a harness
                s.Panel("sheet", X(middle, 0, 0.0165f), Vector3.right * (width - 0.04f), Vector3.up * (height - 0.04f),
                    Vector3.forward);
                foreach (int up in new[] {-1, 1})
                {
                    s.Box("frame", X(middle, up * 0.45f, 0.028f), new Vector3(width, 0.03f, 0.024f));
                    s.Box("dark", X(middle - width / 2 - gap / 2, up * 0.55f), new Vector3(gap + 0.03f, 0.07f, 0.05f));
                    s.Box("frame", X(middle, up * height / 2), new Vector3(width, 0.014f, 0.04f));
                }

                s.Box("tape", X(middle, 0, 0.024f), new Vector3(width, 0.05f, 0.014f));
            }
        }

        private static void Dish(Shape s)
        {
            Vector3 foot = new Vector3(-0.12f, HalfHeight + 0.04f, 0.05f);
            Vector3 hinge = foot + Vector3.up * 0.34f;
            s.Turn("frame", foot, foot + Vector3.up * 0.05f, 0.16f, 0.14f);
            s.Turn("frame", foot, hinge, 0.045f, 0.045f);
            s.Turn("dark", hinge - Vector3.right * 0.11f, hinge + Vector3.right * 0.11f, 0.075f, 0.075f);

            Quaternion look = Quaternion.Euler(-24, 0, 0); // Turns up towards the telescope
            Vector3 axis = look * Vector3.up, center = hinge + axis * 0.08f;
            const float radius = 0.66f, depth = 0.19f;
            List<Vector2> front = new List<Vector2>(), back = new List<Vector2>();
            for (int i = 0; i <= 14; i++)
            {
                float r = radius * i / 14;
                front.Add(new Vector2(r, 0.02f + depth * r * r / (radius * radius)));
                back.Add(new Vector2(r + 0.004f * i / 14, depth * r * r / (radius * radius)));
            }

            back.Add(new Vector2(radius + 0.01f, depth + 0.01f));
            back.Add(front[14]);
            s.Lathe("paint", center, look, front, 56, true);
            s.Lathe("paint", center, look, back, 56, false);
            Vector3 focus = center + axis * 0.5f;
            for (int i = 0; i < 3; i++)
            {
                Vector3 rim = center + look * (Quaternion.Euler(0, 120 * i + 30, 0) * new Vector3(radius * 0.93f, depth * 0.9f, 0));
                s.Turn("frame", rim, focus, 0.01f, 0.01f);
            }

            s.Turn("dark", focus - axis * 0.09f, focus + axis * 0.03f, 0.075f, 0.045f);
            s.Turn("paint", focus + axis * 0.03f, focus + axis * 0.1f, 0.055f, 0.055f);
        }

        private static void Telescope(Shape s)
        {
            Vector3 start = new Vector3(0, 0.12f, -HalfWidth), out_ = Vector3.back;
            Quaternion look = Quaternion.FromToRotation(Vector3.up, out_);
            s.Turn("frame", start, start + out_ * 0.06f, 0.42f, 0.42f);
            s.Lathe("silver", start, look, new List<Vector2> {new Vector2(0.33f, 0.06f), new Vector2(0.33f, 0.56f)}, 48, false);
            s.Lathe("frame", start, look, new List<Vector2>
            {
                new Vector2(0.33f, 0.53f), new Vector2(0.35f, 0.53f), new Vector2(0.35f, 0.62f), new Vector2(0.3f, 0.62f)
            }, 48, false);
            s.Lathe("black", start, look, new List<Vector2> {new Vector2(0.27f, 0.3f), new Vector2(0.3f, 0.62f)}, 48, true);
            s.Lathe("lens", start, look, new List<Vector2>
            {
                new Vector2(0, 0.37f), new Vector2(0.1f, 0.362f), new Vector2(0.19f, 0.338f), new Vector2(0.275f, 0.3f)
            }, 48, true);
            s.Turn("dark", start + out_ * 0.37f, start + out_ * 0.43f, 0.06f, 0.05f);
            foreach (int x in new[] {-1, 1})
            {
                s.Turn("frame", new Vector3(x * 0.5f, 0.52f, -HalfWidth), start + new Vector3(x * 0.29f, 0.17f, -0.46f), 0.014f,
                    0.014f);
            }

            // Sensors below it
            s.Box("black", new Vector3(-0.42f, -0.6f, -HalfWidth - 0.07f), new Vector3(0.24f, 0.2f, 0.14f));
            s.Turn("lens", new Vector3(-0.42f, -0.6f, -HalfWidth - 0.14f), new Vector3(-0.42f, -0.6f, -HalfWidth - 0.17f), 0.06f,
                0.06f);
            s.Box("paint", new Vector3(0.36f, -0.62f, -HalfWidth - 0.05f), new Vector3(0.42f, 0.26f, 0.1f));
            s.Box("dark", new Vector3(0.36f, -0.62f, -HalfWidth - 0.105f), new Vector3(0.3f, 0.14f, 0.012f));
        }

        private static void Engines(Shape s)
        {
            float deck = -HalfHeight - 0.04f;
            s.Lathe("frame", new Vector3(0, deck, 0), Quaternion.identity, new List<Vector2>
            {
                new Vector2(0.52f, -0.1f), new Vector2(0.56f, -0.1f), new Vector2(0.56f, 0), new Vector2(0.52f, 0)
            }, 56, false);
            Nozzle(s, new Vector3(0, deck, 0), 0.07f, 0.27f, 0.42f);
            foreach (int x in new[] {-1, 1})
            {
                foreach (int z in new[] {-1, 1})
                {
                    Vector3 corner = new Vector3(x * 0.62f, deck, z * 0.62f);
                    s.Box("dark", corner + Vector3.down * 0.03f, new Vector3(0.15f, 0.06f, 0.15f));
                    Nozzle(s, corner + Vector3.down * 0.05f, 0.02f, 0.055f, 0.12f);
                }
            }
        }

        private static void Nozzle(Shape s, Vector3 top, float throat, float mouth, float length)
        {
            List<Vector2> bell = new List<Vector2>();
            for (int i = 0; i <= 12; i++)
            {
                float part = i / 12f;
                bell.Add(new Vector2(Mathf.Lerp(throat, mouth, Mathf.Pow(part, 0.62f)), -length * part));
            }

            List<Vector2> outside = new List<Vector2>(bell);
            outside.Reverse(); // Upwards, as every profile
            s.Lathe("nozzle", top, Quaternion.identity, outside, 40, false);
            s.Lathe("black", top, Quaternion.identity, outside, 40, true);
        }

        private static void Details(Shape s)
        {
            float deck = HalfHeight + 0.04f;
            // Star trackers look out to two sides
            foreach (int side in new[] {-1, 1})
            {
                Vector3 seat = new Vector3(0.5f, deck, 0.42f * side);
                Quaternion look = Quaternion.Euler(34 * side, 0, -26);
                s.Box("dark", seat + Vector3.up * 0.05f, new Vector3(0.2f, 0.1f, 0.2f));
                s.Lathe("black", seat + Vector3.up * 0.1f, look, new List<Vector2>
                {
                    new Vector2(0.06f, 0), new Vector2(0.065f, 0.1f), new Vector2(0.11f, 0.3f)
                }, 32, false);
                s.Lathe("black", seat + Vector3.up * 0.1f, look, new List<Vector2>
                {
                    new Vector2(0, 0.08f), new Vector2(0.055f, 0.1f), new Vector2(0.106f, 0.3f)
                }, 32, true);
            }

            // Navigation antennas, a long whip antenna on each side and electronics boxes
            foreach (int side in new[] {-1, 1})
            {
                Vector3 seat = new Vector3(-0.6f, deck, 0.6f * side);
                s.Turn("frame", seat, seat + Vector3.up * 0.04f, 0.09f, 0.09f);
                s.Lathe("paint", seat + Vector3.up * 0.04f, Quaternion.identity, new List<Vector2>
                {
                    new Vector2(0.075f, 0), new Vector2(0.07f, 0.03f), new Vector2(0.045f, 0.055f), new Vector2(0, 0.065f)
                }, 28, false);
                Vector3 whip = new Vector3(0.7f * side, -HalfHeight, -0.7f);
                s.Turn("dark", whip, whip + new Vector3(0.05f * side, -0.05f, -0.05f), 0.025f, 0.02f);
                s.Turn("frame", whip, whip + new Vector3(0.34f * side, -0.42f, -0.34f), 0.008f, 0.005f);
                s.Box("paint", new Vector3(side * (HalfWidth + 0.05f), 0.62f, -0.32f), new Vector3(0.1f, 0.3f, 0.42f));
                s.Box("dark", new Vector3(side * (HalfWidth + 0.04f), 0.6f, 0.34f), new Vector3(0.08f, 0.36f, 0.3f));
                s.Turn("frame", new Vector3(side * (HalfWidth + 0.02f), 0.3f, -0.6f),
                    new Vector3(side * (HalfWidth + 0.02f), -0.85f, -0.6f), 0.016f, 0.016f);
            }

            s.Box("silver", new Vector3(0.42f, deck + 0.05f, -0.52f), new Vector3(0.36f, 0.1f, 0.26f));
            s.Box("dark", new Vector3(-0.42f, deck + 0.035f, -0.5f), new Vector3(0.26f, 0.07f, 0.3f));
        }

        private static void MakeMaterials()
        {
            Texture foil = Resources.Load<Texture>("Textures/Spacecraft/foil_n");
            Texture weave = Resources.Load<Texture>("Textures/Spacecraft/carbon_fiber_normal");
            materials = new Dictionary<string, Material>
            {
                ["gold"] = Make(new Color(1, 0.66f, 0.2f), 1, 0.76f, foil, 1.25f),
                ["silver"] = Make(new Color(0.88f, 0.89f, 0.92f), 1, 0.72f, foil, 0.9f),
                ["tape"] = Make(new Color(0.86f, 0.6f, 0.24f), 0.9f, 0.5f),
                ["frame"] = Make(new Color(0.7f, 0.72f, 0.75f), 0.9f, 0.58f),
                ["paint"] = Make(new Color(0.9f, 0.9f, 0.88f), 0, 0.38f),
                ["sheet"] = Make(new Color(0.66f, 0.67f, 0.68f), 0.1f, 0.35f, weave, 0.5f),
                ["carbon"] = Make(new Color(0.07f, 0.07f, 0.08f), 0.1f, 0.5f, weave, 0.7f),
                ["dark"] = Make(new Color(0.12f, 0.125f, 0.14f), 0.5f, 0.45f),
                ["black"] = Make(new Color(0.015f, 0.015f, 0.018f), 0, 0.15f),
                ["nozzle"] = Make(new Color(0.42f, 0.38f, 0.36f), 0.95f, 0.66f),
                ["lens"] = Make(new Color(0.06f, 0.1f, 0.2f), 0.7f, 0.97f),
                ["cells"] = Make(Color.white, 0.35f, 0.9f),
                ["radiator"] = Make(Color.white, 0.75f, 0.92f)
            };
            materials["cells"].mainTexture = Cells();
            materials["radiator"].mainTexture = Tiles();
        }

        private static Material Make(Color color, float metal, float smooth, Texture relief = null, float strength = 1)
        {
            Material material = new Material(Resources.Load<Shader>("Shaders/MissionView/Craft")) {color = color};
            material.SetFloat("_Metallic", metal);
            material.SetFloat("_Glossiness", smooth);
            material.SetFloat("_BumpScale", strength);
            if (relief != null)
            {
                material.SetTexture("_BumpMap", relief);
            }

            return material;
        }

        /// <summary>One solar panel: dark blue cells with cut corners, contact lines and gaps. Alpha is the smoothness.</summary>
        private static Texture2D Cells()
        {
            const int width = 512, height = 1024, columns = 6, rows = 11;
            System.Random random = new System.Random(4);
            float[] shade = new float[columns * rows];
            for (int i = 0; i < shade.Length; i++)
            {
                shade[i] = 0.88f + 0.24f * (float) random.NextDouble();
            }

            Color32[] pixels = new Color32[width * height];
            Color gap = new Color(0.32f, 0.33f, 0.36f, 0.4f), line = new Color(0.62f, 0.66f, 0.74f, 0.75f);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float u = (float) x / width * columns, v = (float) y / height * rows;
                    int column = (int) u, row = (int) v;
                    u -= column;
                    v -= row;
                    float edgeX = Mathf.Min(u, 1 - u), edgeY = Mathf.Min(v, 1 - v);
                    Color color;
                    if (edgeX < 0.028f || edgeY < 0.025f || edgeX + edgeY < 0.16f)
                    {
                        color = gap;
                    }
                    else if (Mathf.Abs(u - 0.33f) < 0.01f || Mathf.Abs(u - 0.67f) < 0.01f)
                    {
                        color = line;
                    }
                    else
                    {
                        float finger = Mathf.Repeat(v * 22, 1) < 0.16f ? 1.35f : 1;
                        float tone = shade[row * columns + column] * finger;
                        color = new Color(0.035f * tone, 0.075f * tone, 0.235f * tone, 1);
                    }

                    pixels[y * width + x] = color;
                }
            }

            return Picture(width, height, pixels);
        }

        /// <summary>Radiator of square mirrors.</summary>
        private static Texture2D Tiles()
        {
            const int size = 512, count = 14;
            System.Random random = new System.Random(7);
            float[] shade = new float[count * count];
            for (int i = 0; i < shade.Length; i++)
            {
                shade[i] = 0.9f + 0.1f * (float) random.NextDouble();
            }

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float) x / size * count, v = (float) y / size * count;
                    float tone = shade[(int) v * count + (int) u];
                    bool joint = Mathf.Repeat(u, 1) < 0.05f || Mathf.Repeat(v, 1) < 0.05f;
                    pixels[y * size + x] = joint
                        ? new Color(0.45f, 0.46f, 0.48f, 0.4f)
                        : new Color(0.86f * tone, 0.9f * tone, 0.96f * tone, 1);
                }
            }

            return Picture(size, size, pixels);
        }

        private static Texture2D Picture(int width, int height, Color32[] pixels)
        {
            Texture2D picture = new Texture2D(width, height, TextureFormat.RGBA32, true) {anisoLevel = 8};
            picture.SetPixels32(pixels);
            picture.Apply(true, true);
            return picture;
        }

        /// <summary>Collects simple solids and makes one mesh for every material.</summary>
        private class Shape
        {
            private class Part
            {
                public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
                public readonly List<Vector2> Places = new List<Vector2>();
                public readonly List<int> Triangles = new List<int>();
            }

            private readonly Dictionary<string, Part> parts = new Dictionary<string, Part>();

            private Part For(string material)
            {
                if (!parts.TryGetValue(material, out Part part))
                {
                    parts[material] = part = new Part();
                }

                return part;
            }

            private static void Corner(Part part, Vector3 point, Vector3 normal, Vector2 place)
            {
                part.Points.Add(point);
                part.Normals.Add(normal);
                part.Places.Add(place);
            }

            /// <summary>A triangle that is seen from the side of its normals.</summary>
            private static void Triangle(Part part, int a, int b, int c)
            {
                Vector3 facing = Vector3.Cross(part.Points[b] - part.Points[a], part.Points[c] - part.Points[a]);
                Vector3 wanted = part.Normals[a] + part.Normals[b] + part.Normals[c];
                part.Triangles.Add(a);
                part.Triangles.Add(Vector3.Dot(facing, wanted) >= 0 ? b : c);
                part.Triangles.Add(Vector3.Dot(facing, wanted) >= 0 ? c : b);
            }

            /// <summary>A flat rectangle around a middle point. The whole picture of the material fills it.</summary>
            public void Panel(string material, Vector3 middle, Vector3 across, Vector3 up, Vector3 normal, float repeat = 0)
            {
                Part part = For(material);
                int first = part.Points.Count;
                Vector2 size = repeat > 0 ? new Vector2(across.magnitude, up.magnitude) * repeat : Vector2.one;
                Corner(part, middle - across / 2 - up / 2, normal, Vector2.zero);
                Corner(part, middle + across / 2 - up / 2, normal, new Vector2(size.x, 0));
                Corner(part, middle + across / 2 + up / 2, normal, size);
                Corner(part, middle - across / 2 + up / 2, normal, new Vector2(0, size.y));
                Triangle(part, first, first + 1, first + 2);
                Triangle(part, first, first + 2, first + 3);
            }

            public void Box(string material, Vector3 middle, Vector3 size)
            {
                Box(material, middle, size, Quaternion.identity, 3);
            }

            public void Box(string material, Vector3 middle, Vector3 size, Quaternion turn, float repeat)
            {
                Vector3 x = turn * Vector3.right, y = turn * Vector3.up, z = turn * Vector3.forward;
                foreach (int side in new[] {-1, 1})
                {
                    Panel(material, middle + x * (side * size.x / 2), z * size.z, y * size.y, x * side, repeat);
                    Panel(material, middle + y * (side * size.y / 2), x * size.x, z * size.z, y * side, repeat);
                    Panel(material, middle + z * (side * size.z / 2), x * size.x, y * size.y, z * side, repeat);
                }
            }

            /// <summary>A closed cylinder or cone between two points.</summary>
            public void Turn(string material, Vector3 from, Vector3 to, float startRadius, float endRadius)
            {
                float length = (to - from).magnitude;
                Quaternion look = Quaternion.FromToRotation(Vector3.up, to - from);
                int count = Mathf.Max(startRadius, endRadius) > 0.05f ? 36 : 14;
                Lathe(material, from, look, new List<Vector2>
                {
                    new Vector2(0, 0), new Vector2(startRadius, 0), new Vector2(endRadius, length), new Vector2(0, length)
                }, count, false);
            }

            /// <summary>Turns a profile (radius, height) around the up axis.</summary>
            /// <param name="inside">True to see it from the axis, as the inside of a bowl</param>
            public void Lathe(string material, Vector3 origin, Quaternion look, List<Vector2> profile, int count, bool inside)
            {
                Part part = For(material);
                float along = 0;
                for (int i = 1; i < profile.Count; i++)
                {
                    Vector2 a = profile[i - 1], b = profile[i], edge = b - a;
                    if (edge.sqrMagnitude < 1e-10f)
                    {
                        continue;
                    }

                    // Smooth between edges that bend a little, sharp at corners
                    Vector2 normalA = Side(edge), normalB = normalA;
                    if (i > 1 && Vector2.Angle(profile[i - 1] - profile[i - 2], edge) < 32)
                    {
                        normalA = (normalA + Side(profile[i - 1] - profile[i - 2])).normalized;
                    }

                    if (i + 1 < profile.Count && Vector2.Angle(profile[i + 1] - profile[i], edge) < 32)
                    {
                        normalB = (normalB + Side(profile[i + 1] - profile[i])).normalized;
                    }

                    if (inside)
                    {
                        normalA = -normalA;
                        normalB = -normalB;
                    }

                    int first = part.Points.Count;
                    float next = along + edge.magnitude;
                    for (int j = 0; j <= count; j++)
                    {
                        float angle = 2 * Mathf.PI * j / count;
                        Vector3 outward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                        float around = 2 * j / (float) count;
                        Corner(part, origin + look * (outward * a.x + Vector3.up * a.y),
                            look * (outward * normalA.x + Vector3.up * normalA.y), new Vector2(around, along));
                        Corner(part, origin + look * (outward * b.x + Vector3.up * b.y),
                            look * (outward * normalB.x + Vector3.up * normalB.y), new Vector2(around, next));
                    }

                    along = next;
                    for (int j = 0; j < count; j++)
                    {
                        int p = first + 2 * j;
                        if (a.x > 0)
                        {
                            Triangle(part, p, p + 2, p + 1);
                        }

                        if (b.x > 0)
                        {
                            Triangle(part, p + 1, p + 2, p + 3);
                        }
                    }
                }
            }

            private static Vector2 Side(Vector2 edge)
            {
                return new Vector2(edge.y, -edge.x).normalized;
            }

            public void AddTo(Transform parent, Dictionary<string, Material> materials)
            {
                foreach (KeyValuePair<string, Part> part in parts)
                {
                    Mesh mesh = new Mesh {name = part.Key, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32};
                    mesh.SetVertices(part.Value.Points);
                    mesh.SetNormals(part.Value.Normals);
                    mesh.SetUVs(0, part.Value.Places);
                    mesh.SetTriangles(part.Value.Triangles, 0);
                    mesh.RecalculateTangents();
                    GameObject item = new GameObject(part.Key, typeof(MeshFilter), typeof(MeshRenderer)) {layer = parent.gameObject.layer};
                    item.transform.SetParent(parent, false);
                    item.GetComponent<MeshFilter>().sharedMesh = mesh;
                    item.GetComponent<MeshRenderer>().sharedMaterial = materials[part.Key];
                }
            }
        }
    }
}
