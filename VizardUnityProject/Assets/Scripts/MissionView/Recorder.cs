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
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace MissionView
{
    /// <summary>
    /// Saves what the window shows as a PNG picture or as an AVI video (Motion JPEG, which needs no other program).
    /// Files go to the folder "Vizard" in the user's pictures and videos.
    /// </summary>
    public class Recorder : MonoBehaviour
    {
        private const int FramesPerSecond = 30, MostHeight = 1080, MostWaiting = 10;
        private const long MostBytes = 1000L * 1024 * 1024; // Old players stop at larger files

        public Action<string> Said;
        public bool Recording => video != null;
        public double Seconds => Time.realtimeSinceStartupAsDouble - started;

        private VideoFile video;
        private Task writing = Task.CompletedTask;
        private int waiting; // Frames on their way to the file
        private double started;
        private int lastFrame;

        private static string Folder(Environment.SpecialFolder kind)
        {
            string home = Environment.GetFolderPath(kind);
            if (string.IsNullOrEmpty(home))
            {
                home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            }

            string folder = Path.Combine(home, "Vizard");
            Directory.CreateDirectory(folder);
            return folder;
        }

        private static string FileName(Environment.SpecialFolder kind, string extension)
        {
            string run = Path.GetFileName(Path.GetDirectoryName(DataManager.FilePath ?? "") ?? "");
            StringBuilder name = new StringBuilder();
            foreach (char letter in run)
            {
                name.Append(char.IsLetterOrDigit(letter) || letter == '-' || letter == '_' ? letter : '-');
            }

            return Path.Combine(Folder(kind), $"vizard-{name}-{DateTime.Now:yyyyMMdd-HHmmss}.{extension}");
        }

        public void SaveImage()
        {
            StartCoroutine(TakePicture());
        }

        private IEnumerator TakePicture()
        {
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                string path = FileName(Environment.SpecialFolder.MyPictures, "png");
                File.WriteAllBytes(path, picture.EncodeToPNG());
                Said?.Invoke("Saved " + path);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Said?.Invoke("The picture was not saved: " + error.Message);
            }
            finally
            {
                Destroy(picture);
            }
        }

        public void ToggleVideo()
        {
            if (Recording)
            {
                Stop();
                return;
            }

            // Even sizes, at most 1080 lines
            float scale = Mathf.Min(1, (float) MostHeight / Screen.height);
            int width = (int) (Screen.width * scale) / 2 * 2, height = (int) (Screen.height * scale) / 2 * 2;
            try
            {
                video = new VideoFile(FileName(Environment.SpecialFolder.MyVideos, "avi"), width, height, FramesPerSecond);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Said?.Invoke("The video was not started: " + error.Message);
                return;
            }

            started = Time.realtimeSinceStartupAsDouble;
            lastFrame = -1;
            StartCoroutine(TakeVideo(video));
        }

        private IEnumerator TakeVideo(VideoFile file)
        {
            WaitForEndOfFrame end = new WaitForEndOfFrame();
            while (video == file)
            {
                yield return end;
                int frame = (int) (Seconds * FramesPerSecond);
                if (video != file || frame <= lastFrame || waiting >= MostWaiting)
                {
                    continue; // A slow computer repeats the last picture instead of slowing down
                }

                int times = frame - lastFrame;
                lastFrame = frame;
                RenderTexture screen = RenderTexture.GetTemporary(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
                RenderTexture small = RenderTexture.GetTemporary(file.Width, file.Height, 0, RenderTextureFormat.ARGB32);
                ScreenCapture.CaptureScreenshotIntoRenderTexture(screen);
                if (SystemInfo.graphicsUVStartsAtTop)
                {
                    Graphics.Blit(screen, small, new Vector2(1, -1), new Vector2(0, 1));
                }
                else
                {
                    Graphics.Blit(screen, small);
                }

                RenderTexture.ReleaseTemporary(screen);
                waiting++;
                AsyncGPUReadback.Request(small, 0, TextureFormat.RGBA32, request =>
                {
                    RenderTexture.ReleaseTemporary(small);
                    if (request.hasError)
                    {
                        waiting--;
                        return;
                    }

                    byte[] pixels = request.GetData<byte>().ToArray();
                    writing = writing.ContinueWith(before => file.Add(ImageConversion.EncodeArrayToJPG(pixels,
                        GraphicsFormat.R8G8B8A8_UNorm, (uint) file.Width, (uint) file.Height, 0, 88), times));
                    writing.ContinueWith(done => System.Threading.Interlocked.Decrement(ref waiting));
                });

                if (file.Bytes > MostBytes)
                {
                    Stop();
                }
            }
        }

        private void Stop()
        {
            VideoFile file = video;
            video = null;
            AsyncGPUReadback.WaitAllRequests();
            writing = writing.ContinueWith(before => file.Close());
            Said?.Invoke("Saved " + file.Name);
        }

        private void OnDestroy()
        {
            if (Recording)
            {
                Stop();
            }

            writing.Wait(5000); // The file is only complete with its index
        }

        /// <summary>An AVI file of JPEG pictures.</summary>
        private class VideoFile
        {
            public readonly string Name;
            public readonly int Width, Height;
            private readonly BinaryWriter file;
            private readonly List<int> starts = new List<int>(), sizes = new List<int>();
            private long moviStart;
            private int largest;

            public long Bytes { get; private set; }

            public VideoFile(string name, int width, int height, int rate)
            {
                Name = name;
                Width = width;
                Height = height;
                file = new BinaryWriter(File.Create(name));
                Header(rate);
            }

            private void Text(string four)
            {
                file.Write(Encoding.ASCII.GetBytes(four));
            }

            private void Header(int rate)
            {
                file.BaseStream.Position = 0;
                Text("RIFF");
                file.Write((int) (file.BaseStream.Length - 8));
                Text("AVI ");
                Text("LIST");
                file.Write(192);
                Text("hdrl");
                Text("avih");
                file.Write(56);
                file.Write(1000000 / rate);
                file.Write(largest * rate);
                file.Write(0);
                file.Write(0x10); // Has an index
                file.Write(starts.Count);
                file.Write(0);
                file.Write(1);
                file.Write(largest);
                file.Write(Width);
                file.Write(Height);
                file.Write(new byte[16]);
                Text("LIST");
                file.Write(116);
                Text("strl");
                Text("strh");
                file.Write(56);
                Text("vids");
                Text("MJPG");
                file.Write(0);
                file.Write(0);
                file.Write(0);
                file.Write(1);
                file.Write(rate);
                file.Write(0);
                file.Write(starts.Count);
                file.Write(largest);
                file.Write(-1);
                file.Write(0);
                file.Write((short) 0);
                file.Write((short) 0);
                file.Write((short) Width);
                file.Write((short) Height);
                Text("strf");
                file.Write(40);
                file.Write(40);
                file.Write(Width);
                file.Write(Height);
                file.Write((short) 1);
                file.Write((short) 24);
                Text("MJPG");
                file.Write(Width * Height * 3);
                file.Write(new byte[16]);
                Text("LIST");
                file.Write((int) (moviStart > 0 ? moviEnd - moviStart : 0));
                moviStart = file.BaseStream.Position;
                Text("movi");
            }

            private long moviEnd;

            public void Add(byte[] picture, int times)
            {
                for (int i = 0; i < times; i++)
                {
                    starts.Add((int) (file.BaseStream.Position - moviStart));
                    sizes.Add(picture.Length);
                    Text("00dc");
                    file.Write(picture.Length);
                    file.Write(picture);
                    if (picture.Length % 2 == 1)
                    {
                        file.Write((byte) 0);
                    }
                }

                largest = Math.Max(largest, picture.Length);
                Bytes = file.BaseStream.Position;
            }

            public void Close()
            {
                moviEnd = file.BaseStream.Position;
                Text("idx1");
                file.Write(starts.Count * 16);
                for (int i = 0; i < starts.Count; i++)
                {
                    Text("00dc");
                    file.Write(0x10); // Every picture is complete
                    file.Write(starts[i]);
                    file.Write(sizes[i]);
                }

                Header(FramesPerSecond);
                file.Dispose();
            }
        }
    }
}
