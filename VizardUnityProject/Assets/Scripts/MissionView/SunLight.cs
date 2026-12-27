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
using UnityEngine;

namespace MissionView
{
    /// <summary>
    /// Where the sunlight comes from. A recording without a Sun but with a date gets the true direction; Vizard would
    /// light it from a fixed side.
    /// </summary>
    public static class SunLight
    {
        private static readonly Vector3 Fixed = new Vector3(1, 0, 0); // Vizard's light without a Sun
        private static Transform light;
        private static GameObject disc;

        /// <summary>Unit vector to the Sun from the target of the camera, in Unity axes.</summary>
        public static Vector3 Direction { get; private set; } = Fixed;

        /// <summary>True if the direction is that of the real Sun.</summary>
        public static bool Known { get; private set; }

        public static void Reset()
        {
            Direction = Fixed;
            Known = false;
            light = null;
            disc = null;
        }

        public static void Update(DateTime? epoch)
        {
            if (CelestialBodyStateUtilities.SunMsgAvailable)
            {
                Vector3 toSun = CelestialBodyStateUtilities.SunTransform.position -
                                MainCameraUtilities.CameraTarget.transform.position;
                Known = toSun.sqrMagnitude > 0;
                Direction = Known ? toSun.normalized : Fixed;
                return;
            }

            if (!epoch.HasValue)
            {
                return;
            }

            Vec3 sun = RunHistory.SunFromEarth(epoch.Value.AddSeconds(MessageList.CurrentMessage.CurrentTime.SimTimeElapsed / 1e9));
            Direction = ToUnity(sun);
            Known = true;
            if (light == null)
            {
                GameObject found = GameObject.FindWithTag("DefaultMainLight");
                if (found == null)
                {
                    return;
                }

                light = found.transform;
                found.GetComponent<DirectionalLightPointingHandler>().enabled = false;
                MakeDisc();
            }

            light.rotation = Quaternion.LookRotation(-Direction);
            Camera camera = MainCameraUtilities.MainCamera;
            float distance = camera.farClipPlane * 0.7f;
            disc.transform.position = camera.transform.position + Direction * distance;
            disc.transform.rotation = Quaternion.LookRotation(Direction, camera.transform.up);
            disc.transform.localScale = Vector3.one * (2 * distance * 0.00465f * 40); // 40 times the disc of the Sun
            disc.SetActive(CelestialBodyStateUtilities.ViewIsLocal);
        }

        private static void MakeDisc()
        {
            disc = new GameObject("Mission View Sun", typeof(MeshFilter), typeof(MeshRenderer));
            disc.transform.SetParent(light.parent, false);
            Mesh mesh = new Mesh
            {
                vertices = new[]
                {
                    new Vector3(-1, -1), new Vector3(1, -1), new Vector3(1, 1), new Vector3(-1, 1)
                },
                uv = new[] {Vector2.zero, Vector2.right, Vector2.one, Vector2.up},
                triangles = new[] {0, 1, 2, 0, 2, 3}
            };
            disc.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = disc.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = new Material(Resources.Load<Shader>("Shaders/MissionView/Sun"));
            renderer.sharedMaterial.SetFloat("_Size", 40);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>Direction in inertial axes as a unit vector in Unity's axes.</summary>
        public static Vector3 ToUnity(Vec3 v)
        {
            double length = v.Length;
            return length > 0
                ? new Vector3((float) (v.Y / length), (float) (v.Z / length), (float) (-v.X / length))
                : Vector3.zero;
        }
    }
}
