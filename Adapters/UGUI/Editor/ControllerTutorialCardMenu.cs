using System.IO;
using ControllerTutorialKit.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ControllerTutorialKit.Adapters.UGUI.EditorTools
{
    /// <summary>
    /// Editor commands for the tutorial's card: put a tutorial in the scene with its card
    /// already built, rebuild a card after its style or profile changed, and write pictures of
    /// the card and of the controller drawing to disk so both can be looked at with no headset.
    /// </summary>
    public static class ControllerTutorialCardMenu
    {
        public const string RootName = "ControllerTutorial";
        public const string StylePath = ControllerTutorialKitMenu.AssetFolder + "/ControllerTutorialCardStyle.asset";

        private const string MenuRoot = ControllerTutorialKitMenu.MenuRoot;
        private const string PreviewFolder = "Temp/ControllerTutorialKit";

        [MenuItem(MenuRoot + "Add Tutorial To Scene", false, 0)]
        private static void AddToScene()
        {
            if (Refused()) return;

            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Add Controller Tutorial");

            // Somewhere visible in the scene view. In play it moves in front of the viewer.
            root.transform.SetPositionAndRotation(new Vector3(0f, 1.5f, 1.4f), Quaternion.identity);

            var tutorial = Undo.AddComponent<ControllerTutorial>(root);
            ControllerTutorialCard card = BuildCard(tutorial, null);

            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);

            Debug.Log("[ControllerTutorial] Added '" + RootName + "' with its card. Press Play: " +
                      "it stands in front of the viewer and runs the trigger and grab lessons. " +
                      "To run it as one screen of your own flow, untick the component, subscribe " +
                      "to Completed, and enable it when its turn comes. SAVE THE SCENE.", card);
        }

        [MenuItem(MenuRoot + "Rebuild Card On Selected Tutorial", false, 1)]
        private static void RebuildSelected()
        {
            if (Refused()) return;

            GameObject selected = Selection.activeGameObject;
            ControllerTutorial tutorial = selected != null
                ? selected.GetComponentInParent<ControllerTutorial>(true)
                : null;

            if (tutorial == null)
            {
                Debug.LogError("[ControllerTutorial] Select an object with a Controller Tutorial " +
                               "component (or a child of one) and run this again.");
                return;
            }

            ControllerTutorialCard old = tutorial.GetComponentInChildren<ControllerTutorialCard>(true);
            ControllerTutorialCardStyle style = old != null ? StyleOf(old) : null;

            ControllerTutorialCard card = BuildCard(tutorial, style);
            EditorSceneManager.MarkSceneDirty(tutorial.gameObject.scene);

            Debug.Log("[ControllerTutorial] Rebuilt the card on '" + tutorial.name + "'" +
                      (style != null ? " with its style '" + style.name + "'." : " in the built-in style.") +
                      " SAVE THE SCENE.", card);
        }

        [MenuItem(MenuRoot + "Create Card Style Asset", false, 22)]
        private static void CreateStyle()
        {
            ControllerTutorialCardStyle style =
                ControllerTutorialKitMenu.EnsureAsset<ControllerTutorialCardStyle>(StylePath, out bool created);

            Selection.activeObject = style;
            EditorGUIUtility.PingObject(style);
            Debug.Log(created
                ? "[ControllerTutorial] Created " + StylePath + ". Set its fonts and colours, " +
                  "assign it to the card's Style, then run Rebuild Card On Selected Tutorial."
                : "[ControllerTutorial] The style already exists at " + StylePath + ". Selected it.",
                style);
        }

        /// <summary>
        /// Replace whatever card a tutorial has with a freshly built one. The card is destroyed
        /// and rebuilt rather than patched, so the layout in <see cref="ControllerTutorialCard.Build"/>
        /// is always the truth.
        /// </summary>
        public static ControllerTutorialCard BuildCard(ControllerTutorial tutorial,
                                                       ControllerTutorialCardStyle style)
        {
            foreach (ControllerTutorialCard stale in tutorial.GetComponentsInChildren<ControllerTutorialCard>(true))
                Undo.DestroyObjectImmediate(stale.gameObject);

            var so = new SerializedObject(tutorial);
            var profile = so.FindProperty("_profile").objectReferenceValue as ControllerTutorialProfile;

            ControllerTutorialCard card = ControllerTutorialCard.Build(tutorial.transform, profile, style);
            Undo.RegisterCreatedObjectUndo(card.gameObject, "Build Controller Tutorial Card");
            return card;
        }

        /// <summary>The style asset a card was built with, or null for the built-in one.</summary>
        public static ControllerTutorialCardStyle StyleOf(ControllerTutorialCard card)
            => new SerializedObject(card).FindProperty("_style").objectReferenceValue
                as ControllerTutorialCardStyle;

        // ── Pictures ────────────────────────────────────────────────────────────

        /// <summary>
        /// Write the controller drawing as a PNG, with the trigger and the grab button coloured
        /// as the card colours them. It exists so the drawing can be judged, and retuned, at a
        /// desk: the shapes are numbers in <see cref="ControllerDiagramPainter"/>.
        /// </summary>
        [MenuItem(MenuRoot + "Preview/Write Controller Drawing (PNG)", false, 60)]
        public static void WriteDrawingPreview()
        {
            const int w = ControllerDiagramPainter.Width;
            const int h = ControllerDiagramPainter.Height;

            var style = ScriptableObject.CreateInstance<ControllerTutorialCardStyle>();
            var pixels = new Color[w * h];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = style.CardGround;

            Blend(pixels, ControllerDiagramPainter.BodyCoverage(), style.ControllerBody);

            for (int c = 0; c < TutorialControls.Count; c++)
            {
                var control = (TutorialControl)c;
                Color color = control == TutorialControl.IndexTrigger ? style.Accent
                            : control == TutorialControl.Grip ? style.Success
                            : style.ControlIdle;

                Blend(pixels, ControllerDiagramPainter.ControlCoverage(control), color);
            }

            Object.DestroyImmediate(style);

            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            texture.Apply();

            string path = WritePng(texture, "ControllerDrawing.png");
            Object.DestroyImmediate(texture);

            Debug.Log("[ControllerTutorial] Wrote the controller drawing to " + path +
                      " (trigger in the accent colour, grab button in the success colour).");
        }

        /// <summary>
        /// Build a card off to one side, photograph it straight on, and write the picture as a
        /// PNG. Nothing is left in the scene and the scene is not marked changed.
        /// </summary>
        [MenuItem(MenuRoot + "Preview/Write Card (PNG)", false, 61)]
        public static void WriteCardPreview()
        {
            if (Refused()) return;

            // The selected tutorial's look and wording, else the first one in the open scenes,
            // else the built-in ones.
            ControllerTutorial selected = Selection.activeGameObject != null
                ? Selection.activeGameObject.GetComponentInParent<ControllerTutorial>(true)
                : null;

            if (selected == null)
            {
                ControllerTutorial[] all = Object.FindObjectsByType<ControllerTutorial>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None);
                if (all.Length > 0) selected = all[0];
            }

            ControllerTutorialCard authored = selected != null
                ? selected.GetComponentInChildren<ControllerTutorialCard>(true)
                : null;

            ControllerTutorialCardStyle style = authored != null ? StyleOf(authored) : null;
            ControllerTutorialProfile profile = selected != null
                ? new SerializedObject(selected).FindProperty("_profile").objectReferenceValue
                    as ControllerTutorialProfile
                : null;

            // Far from anything in the scene, so nothing else is in the photograph.
            var origin = new Vector3(0f, -500f, 0f);

            var stage = new GameObject("ControllerTutorialKit Preview") { hideFlags = HideFlags.HideAndDontSave };
            stage.transform.position = origin;

            RenderTexture target = null;
            Texture2D shot = null;
            ControllerTutorialProfile temporary = null;

            try
            {
                if (profile == null)
                {
                    temporary = ScriptableObject.CreateInstance<ControllerTutorialProfile>();
                    profile = temporary;
                }

                ControllerTutorialCard card = ControllerTutorialCard.Build(stage.transform, profile, style);
                foreach (Transform t in stage.GetComponentsInChildren<Transform>(true))
                    t.gameObject.hideFlags = HideFlags.HideAndDontSave;

                var rect = (RectTransform)card.transform;
                float width = rect.rect.width * rect.lossyScale.x;
                float height = rect.rect.height * rect.lossyScale.y;

                var cameraGO = new GameObject("Camera") { hideFlags = HideFlags.HideAndDontSave };
                cameraGO.transform.SetParent(stage.transform, false);

                // A canvas is read from behind its forward axis. Two metres back, as a wearer
                // stands, and in perspective, so the models are seen as they will be.
                const float distance = 2f;
                cameraGO.transform.SetPositionAndRotation(origin - Vector3.forward * distance, Quaternion.identity);

                var camera = cameraGO.AddComponent<Camera>();
                camera.orthographic = false;
                camera.fieldOfView = 2f * Mathf.Atan(height * 0.5f * 1.12f / distance) * Mathf.Rad2Deg;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 8f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.16f, 0.18f, 0.2f, 1f);

                // No lamp is added. The models are lit geometry, and the picture should show
                // them as the open scene's own lighting leaves them, not as a studio would.

                const int pixelsHigh = 1024;
                int pixelsWide = Mathf.RoundToInt(pixelsHigh * width / height);

                target = new RenderTexture(pixelsWide, pixelsHigh, 24, RenderTextureFormat.ARGB32);
                shot = new Texture2D(pixelsWide, pixelsHigh, TextureFormat.RGBA32, false);

                // Walk a session to each state worth looking at, and photograph the card in it.
                var session = new ControllerTutorialSession(profile.Lessons, profile.PressThreshold,
                                                            profile.ReleaseThreshold, false,
                                                            profile.SkipHoldSeconds, profile.IntroSeconds,
                                                            profile.DemoSeconds, profile.PressToContinueAfter);
                session.Begin();

                var idle = new TutorialInput(true, true, 0f, 0f);
                var written = new System.Collections.Generic.List<string>();
                int guard = 0;

                while (session.IsRunning && guard++ < 12)
                {
                    TutorialReading reading = session.Reading;
                    bool worth = reading.IsShowing || written.Count < 4;

                    if (worth)
                    {
                        card.RenderPreview(profile, reading, cameraGO.transform);
                        Canvas.ForceUpdateCanvases();

                        camera.targetTexture = target;
                        camera.Render();

                        RenderTexture previous = RenderTexture.active;
                        RenderTexture.active = target;
                        shot.ReadPixels(new Rect(0, 0, pixelsWide, pixelsHigh), 0, 0);
                        shot.Apply();
                        RenderTexture.active = previous;
                        camera.targetTexture = null;

                        string name = "ControllerTutorialCard_" + (written.Count + 1) + "_" +
                                      reading.Kind + (reading.LessonIndex >= 0 ? "_" + reading.Control : "") + ".png";
                        written.Add(WritePng(shot, name));
                    }

                    if (!reading.IsShowing) break;

                    // A shown step ends by the clock or by a press. One long idle tick is its
                    // whole time (and lets go of every button); a press then moves it on.
                    session.Tick(idle, 60f);
                    if (profile.PressToContinue)
                        session.Tick(new TutorialInput(true, true, 0f, 0f, false, false, true), 0.1f);
                }

                Debug.Log("[ControllerTutorial] Wrote " + written.Count + " card picture(s) (" +
                          (style != null ? "style '" + style.name + "'" : "built-in style") + ", " +
                          width.ToString("0.00") + " m by " + height.ToString("0.00") + " m): " +
                          string.Join(" | ", written));
            }
            finally
            {
                if (target != null) target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(shot);
                Object.DestroyImmediate(stage);
                if (temporary != null) Object.DestroyImmediate(temporary);
            }
        }

        /// <summary>
        /// Before every script reload, release the drawn sprites. The reload clears the statics
        /// that hold them, and they are flagged to survive it, so nothing else ever could.
        /// </summary>
        [InitializeOnLoadMethod]
        private static void ReleaseDrawingsBeforeReload()
        {
            AssemblyReloadEvents.beforeAssemblyReload -= ControllerDiagramPainter.Release;
            AssemblyReloadEvents.beforeAssemblyReload += ControllerDiagramPainter.Release;
        }

        private static void Blend(Color[] pixels, float[] coverage, Color color)
        {
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = Color.Lerp(pixels[i], color, coverage[i]);
        }

        private static string WritePng(Texture2D texture, string fileName)
        {
            Directory.CreateDirectory(PreviewFolder);
            string path = PreviewFolder + "/" + fileName;
            File.WriteAllBytes(path, texture.EncodeToPNG());
            return Path.GetFullPath(path).Replace('\\', '/');
        }

        private static bool Refused()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) return false;

            Debug.LogError("[ControllerTutorial] The editor is in Play mode. Scene edits made " +
                           "now are discarded on exit. Stop playing and run this again.");
            return true;
        }
    }
}
