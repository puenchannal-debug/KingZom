#if UNITY_EDITOR
// สร้างโดย Claude: ตัวช่วยอัดภาพเกมเป็นเฟรม (ทำงานเฉพาะใน Unity Editor ไม่ติดไปกับไฟล์ build)
// กด F9 ระหว่าง Play = เริ่ม/หยุดอัด  ภาพไปอยู่ที่โฟลเดอร์ "Claude outputs/clips/clip_N"
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ClaudeTools
{
    public class ClaudeClipRecorder_byClaude : MonoBehaviour
    {
        const float Fps = 10f;
        const int MaxWidth = 3840;
        bool recording;
        int clipIndex;
        int frame;
        string folder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<ClaudeClipRecorder_byClaude>() != null) return;
            var go = new GameObject("ClaudeClipRecorder_byClaude");
            go.hideFlags = HideFlags.DontSave;
            DontDestroyOnLoad(go);
            go.AddComponent<ClaudeClipRecorder_byClaude>();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f9Key.wasPressedThisFrame) Toggle();
        }

        void Toggle()
        {
            recording = !recording;
            if (recording)
            {
                string root = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Claude outputs", "clips");
                Directory.CreateDirectory(root);
                do { clipIndex++; folder = Path.Combine(root, "clip_" + clipIndex); } while (Directory.Exists(folder));
                Directory.CreateDirectory(folder);
                frame = 0;
                Debug.Log("[ClaudeClipRecorder] REC start -> " + folder);
                StartCoroutine(Capture());
            }
            else Debug.Log("[ClaudeClipRecorder] REC stop, frames: " + frame);
        }

        IEnumerator Capture()
        {
            float next = 0f;
            while (recording)
            {
                yield return new WaitForEndOfFrame();
                if (!recording) break;
                if (Time.unscaledTime < next) continue;
                next = Time.unscaledTime + 1f / Fps;
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                Texture2D outTex = tex;
                if (tex.width > MaxWidth)
                {
                    int h = Mathf.RoundToInt(tex.height * (MaxWidth / (float)tex.width));
                    var rt = RenderTexture.GetTemporary(MaxWidth, h);
                    Graphics.Blit(tex, rt);
                    var prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    outTex = new Texture2D(MaxWidth, h, TextureFormat.RGB24, false);
                    outTex.ReadPixels(new Rect(0, 0, MaxWidth, h), 0, 0);
                    outTex.Apply();
                    RenderTexture.active = prev;
                    RenderTexture.ReleaseTemporary(rt);
                    Destroy(tex);
                }
                File.WriteAllBytes(Path.Combine(folder, $"f_{frame:00000}.jpg"), outTex.EncodeToJPG(85));
                Destroy(outTex);
                frame++;
            }
        }
    }
}
#endif
