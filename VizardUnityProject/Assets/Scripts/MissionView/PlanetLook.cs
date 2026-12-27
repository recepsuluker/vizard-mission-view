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

namespace MissionView
{
    /// <summary>
    /// Gives the Earth a living look: day and night side, city lights, sea glint, clouds and a glowing atmosphere.
    /// Vizard's own high-definition Earth is not part of its open source.
    /// </summary>
    public class PlanetLook
    {
        private const float ShellSize = 1.1f;
        private static readonly int SunId = Shader.PropertyToID("_Sun"), NightId = Shader.PropertyToID("_Night"),
            CloudsId = Shader.PropertyToID("_Clouds"), CenterId = Shader.PropertyToID("_Center"),
            PlanetId = Shader.PropertyToID("_MissionPlanet"), ShineId = Shader.PropertyToID("_MissionShine");
        private PlanetController planet;
        private GameObject dressed; // The model that has the new look
        private Material surface, air;
        private GameObject shell;

        public bool Clouds = true;

        /// <summary>Water, city lights and clouds of the Earth in one picture.</summary>
        public static Texture2D Layers => Resources.Load<Texture2D>("Textures/CelestialBodies/Earth/MissionView/earth_layers");

        public void Update()
        {
            if (planet == null)
            {
                Find();
            }

            if (planet == null)
            {
                Shader.SetGlobalVector(PlanetId, new Vector4(0, 0, 0, 3));
                return;
            }

            if (dressed != planet.planetModel)
            {
                Dress();
            }

            Vector3 center = planet.transform.position;
            float power = Mathf.Clamp((float) PersistentUserSettings.persistentSettingsFromLastSave.SunIntensity, 0.2f, 2);
            Vector3 sun = SunLight.Direction;
            if (CelestialBodyStateUtilities.SunMsgAvailable)
            {
                sun = (CelestialBodyStateUtilities.SunTransform.position - center).normalized;
            }

            Vector4 light = new Vector4(sun.x, sun.y, sun.z, power);
            if (surface != null)
            {
                surface.SetVector(SunId, light);
                surface.SetFloat(NightId, 0.012f + 0.09f * RenderSettings.ambientIntensity);
                surface.SetFloat(CloudsId, Clouds ? 0.85f : 0);
                air.SetVector(SunId, light);
                air.SetVector(CenterId, new Vector4(center.x, center.y, center.z, planet.transform.localScale.x));
            }

            // What the spacecraft mirrors
            Vector3 down = center - MainCameraUtilities.CameraTarget.transform.position;
            if (!MainCameraUtilities.CameraTargetIsSpacecraftOrEffector || down.sqrMagnitude < 1e-6f)
            {
                Shader.SetGlobalVector(PlanetId, new Vector4(0, 0, 0, 3));
                return;
            }

            Vec3 zero = new Vec3();
            double distance = (Vec3.From(MessageList.CurrentMessage.CelestialBodies[planet.planetIndex].Position, zero) -
                               Vec3.From(MessageList.CurrentMessage.Spacecraft[MainCameraUtilities.CameraTargetIndex].Position, zero)).Length;
            float sine = Mathf.Clamp01((float) (planet.planetRadius / distance));
            down.Normalize();
            float lit = Mathf.Clamp01(Vector3.Dot(-down, sun) * 0.85f + 0.3f) * power * sine;
            Shader.SetGlobalVector(PlanetId, new Vector4(down.x, down.y, down.z, Mathf.Sqrt(1 - sine * sine)));
            Shader.SetGlobalVector(ShineId, new Vector4(0.34f, 0.47f, 0.66f) * lit);
        }

        private void Find()
        {
            foreach (GameObject body in CelestialBodyStateUtilities.CelestialBodiesList)
            {
                PlanetController found = body.GetComponent<PlanetController>();
                if (found != null && found.bodyDictionaryKey == "earth")
                {
                    planet = found;
                }
            }
        }

        private void Dress()
        {
            dressed = planet.planetModel;
            surface = null;
            if (shell != null)
            {
                Object.Destroy(shell);
            }

            MeshRenderer renderer = dressed != null ? dressed.GetComponent<MeshRenderer>() : null;
            // A model or a material that the user chose stays as it is
            if (renderer == null || !renderer.sharedMaterial.name.StartsWith("Mesh_earthMaterial") ||
                !VizardGUISettings.UseAtmosphereShaderIfAvailable)
            {
                return;
            }

            Material old = renderer.sharedMaterial;
            Texture day = old.mainTexture;
            day.anisoLevel = 8;
            surface = new Material(Resources.Load<Shader>("Shaders/MissionView/Planet")) {name = "Mission View Earth"};
            surface.mainTexture = day;
            surface.SetTexture("_BumpMap", old.GetTexture("_BumpMap"));
            surface.SetTexture("_LayerTex", Layers);
            renderer.sharedMaterial = surface;

            Mesh sphere = dressed.GetComponent<MeshFilter>().sharedMesh;
            shell = new GameObject("Mission View Air", typeof(MeshFilter), typeof(MeshRenderer)) {layer = dressed.layer};
            shell.transform.SetParent(planet.transform, false);
            shell.transform.localScale = Vector3.one * (ShellSize / sphere.bounds.extents.x * dressed.transform.localScale.x);
            shell.GetComponent<MeshFilter>().sharedMesh = sphere;
            MeshRenderer glow = shell.GetComponent<MeshRenderer>();
            air = new Material(Resources.Load<Shader>("Shaders/MissionView/Air")) {name = "Mission View Air"};
            glow.sharedMaterial = air;
            glow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            glow.receiveShadows = false;
        }
    }
}
