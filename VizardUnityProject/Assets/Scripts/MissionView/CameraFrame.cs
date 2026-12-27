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
    public enum FrameKind { Inertial, BodyFixed, Hill }

    /// <summary>
    /// The frame that the main camera moves with. Vizard keeps a spacecraft in its Hill frame and a planet in
    /// inertial axes; the main camera asks this class, so that every target can be seen in every frame.
    /// </summary>
    public static class CameraFrame
    {
        // Every kind of target keeps its own frame. The first values are what Vizard does.
        private static FrameKind craftFrame = FrameKind.Hill, bodyFrame = FrameKind.Inertial;
        private static bool changed;

        /// <summary>Spacecraft whose orbit gives the Hill frame when the camera looks at a planet.</summary>
        public static int CraftIndex;
        private static int bodyIndex = -1;

        /// <summary>Central body of that spacecraft, -1 until it is known.</summary>
        public static int BodyIndex
        {
            get => bodyIndex;
            set
            {
                changed |= bodyIndex != value;
                bodyIndex = value;
            }
        }

        /// <summary>Camera that stays in place and turns freely.</summary>
        public static bool FreeLook { get; private set; }
        private static float yaw, pitch;

        private static bool OnCraft => MainCameraUtilities.CameraTargetIsSpacecraftOrEffector;

        public static FrameKind Kind
        {
            get => OnCraft ? craftFrame : bodyFrame;
            set
            {
                if (OnCraft)
                {
                    craftFrame = value;
                }
                else
                {
                    bodyFrame = value;
                }

                changed = true;
            }
        }

        public static void Reset()
        {
            craftFrame = FrameKind.Hill;
            bodyFrame = FrameKind.Inertial;
            CraftIndex = 0;
            BodyIndex = -1;
            changed = false;
            SetFreeLook(false);
        }

        /// <summary>Called when the camera got another target.</summary>
        public static void TargetChanged()
        {
            changed = true;
            SetFreeLook(false);
        }

        /// <summary>True if the camera has to follow a frame that moves. Asked by the main camera.</summary>
        public static bool Follows => !SpacecraftStateUtilities.SpacecraftMsgOnly && (OnCraft || BodyIndex >= 0) &&
                                      CelestialBodyStateUtilities.ViewIsLocal;

        /// <summary>True once after the frame was changed: the camera then keeps its place in the new frame.</summary>
        public static bool TakeChange()
        {
            bool result = changed;
            changed = false;
            return result;
        }

        /// <summary>Rotation matrix by rows from inertial axes to the axes that the camera follows.</summary>
        public static double[] Matrix(double[] hillFrame)
        {
            switch (Kind)
            {
                case FrameKind.BodyFixed when BodyIndex >= 0 &&
                                              MessageList.CurrentMessage.CelestialBodies[BodyIndex].Rotation.Count == 9:
                    double[] matrix = new double[9];
                    MessageList.CurrentMessage.CelestialBodies[BodyIndex].Rotation.CopyTo(matrix, 0);
                    return matrix;
                case FrameKind.Hill when OnCraft:
                    return hillFrame;
                case FrameKind.Hill when BodyIndex >= 0 && CraftIndex < MessageList.CurrentMessage.Spacecraft.Count:
                    Vec3 zero = new Vec3();
                    var craft = MessageList.CurrentMessage.Spacecraft[CraftIndex];
                    var body = MessageList.CurrentMessage.CelestialBodies[BodyIndex];
                    Vec3 r = Vec3.From(craft.Position, zero) - Vec3.From(body.Position, zero);
                    Vec3 v = Vec3.From(craft.Velocity, zero) - Vec3.From(body.Velocity, zero);
                    return OrbitVectorMath.CalculateHillFrame(new[] {r.X, r.Y, r.Z}, new[] {v.X, v.Y, v.Z});
                default:
                    return new double[] {1, 0, 0, 0, 1, 0, 0, 0, 1};
            }
        }

        public static void SetFreeLook(bool on)
        {
            FreeLook = on;
            yaw = pitch = 0;
            if (MainCameraUtilities.MainCamera != null)
            {
                MainCameraUtilities.MainCamera.transform.localRotation = Quaternion.identity;
            }
        }

        /// <summary>Turns the camera on its place. Returns false if dragging moves it around the target.</summary>
        public static bool Look(float right, float up)
        {
            if (!FreeLook)
            {
                return false;
            }

            float speed = MainCameraUtilities.UserInputRotateSpeed * 0.4f;
            yaw += right * speed;
            pitch = Mathf.Clamp(pitch - up * speed, -89, 89);
            MainCameraUtilities.MainCamera.transform.localRotation = Quaternion.Euler(pitch, yaw, 0);
            return true;
        }
    }
}
