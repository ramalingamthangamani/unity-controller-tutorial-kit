using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ControllerTutorialKit.Adapters.UGUI
{
    /// <summary>
    /// The tutorial as a world-space card: the lesson's heading and instruction, both
    /// controllers drawn side by side with the control being taught lit on the hand being
    /// asked, one line saying what to do right now, a bar for a hold, and a dot per step.
    ///
    /// It is a view and decides nothing. Every frame it is handed a
    /// <see cref="TutorialReading"/> and draws it.
    ///
    /// <b>ONE ROUTINE BUILDS IT, IN THE EDITOR AND AT RUNTIME.</b> <see cref="Build"/> lays the
    /// whole card out in code. An editor command calls it to put a card in a scene where it
    /// can be looked at and adjusted; a tutorial with no card under it calls the same routine
    /// when it begins. There is no prefab to ship and no second layout to keep in step.
    ///
    /// <b>ITS PICTURES ARE NOT SAVED WITH THE SCENE.</b> The sprites come from
    /// <see cref="ControllerDiagramPainter"/> and are bound in <c>OnEnable</c>, in the editor
    /// as well as in play, so the scene file holds no texture data and the card still draws
    /// whenever it is on screen.
    ///
    /// Nothing on it is pressed with a pointer, so it has no raycaster and no collider. The
    /// controls it responds to are the ones it is teaching.
    ///
    /// <b>WHEN THE REAL CONTROLLER IS IN THE WEARER'S HAND, THE DRAWING STEPS ASIDE.</b> Handed
    /// the controllers through <see cref="BindControllers"/>, the card puts a
    /// <see cref="ControllerCallout"/> on the actual button and replaces its two drawn
    /// controllers with one line sending the wearer's eyes to their hand. The moment no button
    /// can be found (the controller fell asleep, or there is no model at all, as at a desk) the
    /// drawing comes back. The choice is made every frame from what is really on screen.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("Controller Tutorial Kit/Controller Tutorial Card")]
    public class ControllerTutorialCard : MonoBehaviour, IControllerTutorialView
    {
        public const string CanvasName = "TutorialCanvas";

        /// <summary>One controller on the card.</summary>
        [Serializable]
        public class Figure
        {
            public CanvasGroup Group;
            public Image Body;

            [Tooltip("One image per control, in the order of the TutorialControl enum.")]
            public Image[] Controls = Array.Empty<Image>();

            public TMP_Text Label;
        }

        [Header("Look")]
        [Tooltip("Fonts and colours. Left empty, the built-in light style.")]
        [SerializeField] private ControllerTutorialCardStyle _style;

        [Tooltip("The step counter's wording. {0} is the step, {1} the total.")]
        [SerializeField] private string _counterFormat = "STEP {0} OF {1}";

        [Header("Parts (wired by Build)")]
        [SerializeField] private TMP_Text _heading;
        [SerializeField] private TMP_Text _counter;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _instruction;
        [SerializeField] private TMP_Text _status;
        [SerializeField] private GameObject _holdBar;
        [SerializeField] private RectTransform _holdFill;
        [SerializeField] private Image _holdFillImage;
        [SerializeField] private Figure _left = new Figure();
        [SerializeField] private Figure _right = new Figure();
        [SerializeField] private RectTransform _dotRow;
        [SerializeField] private List<Image> _dots = new List<Image>();
        [SerializeField] private Image[] _roundedImages = Array.Empty<Image>();
        [SerializeField] private TMP_Text _lookHint;
        [SerializeField] private GameObject _skipRoot;
        [SerializeField] private TMP_Text _skipLabel;
        [SerializeField] private RectTransform _skipFill;

        // The rig's own controller models, standing on the card in place of the drawing.
        private ControllerPanelModel _panelLeft;
        private ControllerPanelModel _panelRight;
        private bool _modelsTried;
        private bool _modelsShown;
        private Light _displayLight;
        private bool _preview;
        private bool _externalPreview;
        private bool _snap;
        private Transform _previewViewer;
        private TutorialStepKind _shownKind;

        private IControllerTutorialControllers _controllers;
        private ControllerCallout _calloutLeft;
        private ControllerCallout _calloutRight;
        private bool _inHand;
        private int _hintStep = int.MinValue;

        private ControllerTutorialProfile _profile;
        private ControllerTutorialCardStyle _runtimeStyle;

        private int _shownLesson = int.MinValue;
        private int _shownStep = int.MinValue;
        private int _shownStepCount = int.MinValue;
        private bool _shownFinished;
        private string _shownStatus;

        // ── Registration ────────────────────────────────────────────────────────

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register()
        {
            ControllerTutorialServices.RegisterViewFactory(
                (parent, profile) => Build(parent, profile, null), "world-space card (UGUI)");
        }

        // ── Lifecycle ───────────────────────────────────────────────────────────

        private void OnEnable()
        {
            BindSprites();

            // In the editor the card shows its real opening, models and all.
            if (!Application.isPlaying) DrawInEditor();
        }

        // Not playing: an ExecuteAlways Update runs when something in the scene changes, which
        // is when the card may have been moved and the models have to follow it.
        private void Update()
        {
            if (!Application.isPlaying && !_externalPreview) DrawInEditor();
        }

        private void OnDisable()
        {
            HideCallouts();
            HidePanelModels();

            // ⚠ Not playing: DESTROY what the editor preview made, do not merely hide it. Those
            // objects are flagged not to be saved, and such objects are not cleared when Play
            // starts either. Left alive they would stand in the room, orphaned, through the
            // whole play session. Disable is the last call before Play and before a reload.
            if (!Application.isPlaying) DestroyDisplay();
        }

        private void DestroyDisplay()
        {
            DestroyCallouts();

            if (_panelLeft != null) _panelLeft.Destroy();
            if (_panelRight != null) _panelRight.Destroy();
            _panelLeft = null;
            _panelRight = null;
            _modelsTried = false;
            _modelsShown = false;

            if (_displayLight != null)
            {
                if (Application.isPlaying) Destroy(_displayLight.gameObject);
                else DestroyImmediate(_displayLight.gameObject);
                _displayLight = null;
            }
        }

        /// <summary>
        /// Draw the opening exactly as the wearer first sees it, while NOT playing, so that a
        /// card standing in a scene shows the rig's real controllers on it and not a stand-in.
        ///
        /// Everything it makes (the model copies, the lamp) is flagged not to be saved, so the
        /// scene file never gains a copy of the rig's controllers, and is destroyed when the
        /// card is disabled.
        /// </summary>
        private void DrawInEditor()
        {
            ControllerTutorial tutorial = GetComponentInParent<ControllerTutorial>(true);
            ControllerTutorialProfile profile = tutorial != null ? tutorial.Profile : null;
            if (profile == null) return;

            var session = new ControllerTutorialSession(profile.Lessons, profile.PressThreshold,
                                                        profile.ReleaseThreshold, false,
                                                        profile.SkipHoldSeconds, profile.IntroSeconds,
                                                        profile.DemoSeconds, profile.PressToContinueAfter);
            session.Begin();

            _preview = true;
            _snap = true;

            TutorialReading reading = session.Reading;

            _profile = profile;
            SetText(_heading, profile.Heading);
            SetText(_left.Label, profile.LeftName);
            SetText(_right.Label, profile.RightName);
            SetText(_skipLabel, profile.SkipPrompt);

            Render(reading, profile.LessonFor(reading), profile.StatusFor(reading));
        }

        private void OnDestroy()
        {
            DestroyDisplay();

            if (_runtimeStyle == null) return;

            if (Application.isPlaying) Destroy(_runtimeStyle);
            else DestroyImmediate(_runtimeStyle);
        }

        // ── IControllerTutorialView ─────────────────────────────────────────────

        public void Show(ControllerTutorialProfile profile)
        {
            _profile = profile;
            ForgetShown();

            if (!gameObject.activeSelf) gameObject.SetActive(true);

            if (profile != null)
            {
                SetText(_heading, profile.Heading);
                SetText(_left.Label, profile.LeftName);
                SetText(_right.Label, profile.RightName);
                SetText(_skipLabel, profile.SkipPrompt);
            }
        }

        public void BindControllers(IControllerTutorialControllers controllers)
        {
            _controllers = controllers;
            _hintStep = int.MinValue;

            if (controllers == null) HideCallouts();
        }

        public void Hide()
        {
            HideCallouts();
            HidePanelModels();
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        /// <summary>
        /// Draw one state exactly as the wearer would see it, without playing: the models are
        /// made, placed and turned at once. For an editor command that photographs the card.
        /// Everything it makes is flagged not to be saved, and goes when the card is destroyed.
        /// </summary>
        public void RenderPreview(ControllerTutorialProfile profile, in TutorialReading reading,
                                  Transform viewer)
        {
            if (profile == null) return;

            _externalPreview = true;
            _preview = true;
            _snap = true;
            _previewViewer = viewer;

            Show(profile);
            Render(reading, profile.LessonFor(reading), profile.StatusFor(reading));
        }

        public void Render(in TutorialReading reading, ControllerTutorialLesson lesson, string status)
        {
            ControllerTutorialCardStyle style = Style;
            bool finished = reading.IsFinished;

            WriteText(reading, lesson, status, finished);

            // ── The line that says what to do ───────────────────────────────────
            if (_status != null)
            {
                _status.color = reading.Stage == TutorialStage.Release ? style.Success
                              : reading.AnyMissing ? style.Warning
                              : style.Accent;
            }

            // ── The two controllers ─────────────────────────────────────────────
            // The control being asked for breathes, so the eye lands on it before the words
            // are read. Unscaled, so a paused clock does not freeze it.
            float breath = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2.4f);
            Color asking = Color.Lerp(style.Accent, Color.Lerp(style.Accent, Color.white, 0.45f), breath);

            PaintFigure(_left, style, reading, finished, reading.LeftAsked, reading.LeftValue, asking);
            PaintFigure(_right, style, reading, finished, reading.RightAsked, reading.RightValue, asking);

            Transform viewer = _previewViewer != null ? _previewViewer
                             : Camera.main != null ? Camera.main.transform
                             : null;

            // ── The rig's own models, standing on the card ──────────────────────
            bool models = DrawPanelModels(style, reading, lesson, finished, viewer);
            ShowDrawnControllers(!models);

            // ── The real controller, when it is there to point at ───────────────
            bool inHand = false;

            if (_controllers != null && !finished && lesson != null && Application.isPlaying)
            {
                inHand |= DrawCallout(ref _calloutLeft, TutorialHand.Left, style, reading, lesson,
                                      viewer, reading.LeftAsked, reading.LeftValue, asking);
                inHand |= DrawCallout(ref _calloutRight, TutorialHand.Right, style, reading, lesson,
                                      viewer, reading.RightAsked, reading.RightValue, asking);
            }
            else
            {
                HideCallouts();
            }

            ShowInHand(inHand, reading);

            // ── The way out ─────────────────────────────────────────────────────
            bool canSkip = !finished && _profile != null && _profile.SkipHoldSeconds > 0f;
            if (_skipRoot != null && _skipRoot.activeSelf != canSkip) _skipRoot.SetActive(canSkip);
            if (canSkip && _skipFill != null)
                _skipFill.anchorMax = new Vector2(Mathf.Clamp01(reading.SkipProgress), 1f);

            // ── The hold bar ────────────────────────────────────────────────────
            bool showHold = reading.HasHold && !finished;
            if (_holdBar != null && _holdBar.activeSelf != showHold) _holdBar.SetActive(showHold);

            if (showHold && _holdFill != null)
            {
                _holdFill.anchorMax = new Vector2(Mathf.Clamp01(reading.HoldProgress), 1f);
                if (_holdFillImage != null)
                    _holdFillImage.color = reading.Stage == TutorialStage.Release
                        ? style.Success
                        : style.Accent;
            }

            // ── A dot per step ──────────────────────────────────────────────────
            EnsureDots(reading.StepCount, style);

            for (int i = 0; i < _dots.Count && i < reading.StepCount; i++)
            {
                if (_dots[i] == null) continue;

                _dots[i].color = i < reading.StepIndex ? style.Success
                               : i > reading.StepIndex ? style.Track
                               : reading.Stage == TutorialStage.Release ? style.Success
                               : style.Accent;
            }
        }

        // ── Drawing ─────────────────────────────────────────────────────────────

        private ControllerTutorialCardStyle Style
        {
            get
            {
                if (_style != null) return _style;

                if (_runtimeStyle == null)
                {
                    _runtimeStyle = ScriptableObject.CreateInstance<ControllerTutorialCardStyle>();
                    _runtimeStyle.hideFlags = HideFlags.HideAndDontSave;
                }

                return _runtimeStyle;
            }
        }

        // Text is written only when it changes: assigning a TMP string re-lays the mesh out.
        private void WriteText(in TutorialReading reading, ControllerTutorialLesson lesson,
                               string status, bool finished)
        {
            if (reading.LessonIndex != _shownLesson || finished != _shownFinished ||
                reading.Kind != _shownKind)
            {
                _shownLesson = reading.LessonIndex;
                _shownFinished = finished;
                _shownKind = reading.Kind;

                if (finished && _profile != null)
                {
                    SetText(_title, _profile.DoneTitle);
                    SetText(_instruction, _profile.DoneDetail);
                }
                else if (reading.Kind == TutorialStepKind.Intro && _profile != null)
                {
                    SetText(_title, _profile.IntroTitle);
                    SetText(_instruction, _profile.IntroDetail);
                }
                else if (lesson != null)
                {
                    SetText(_title, lesson.Title);
                    SetText(_instruction, lesson.Instruction);
                }
            }

            if (reading.StepIndex != _shownStep || reading.StepCount != _shownStepCount)
            {
                _shownStep = reading.StepIndex;
                _shownStepCount = reading.StepCount;

                SetText(_counter, finished || reading.StepCount == 0
                    ? string.Empty
                    : string.Format(_counterFormat, reading.StepIndex + 1, reading.StepCount));
            }

            if (!ReferenceEquals(status, _shownStatus))
            {
                _shownStatus = status;
                SetText(_status, status);
            }
        }

        private static void PaintFigure(Figure figure, ControllerTutorialCardStyle style,
                                        in TutorialReading reading, bool finished, bool asked,
                                        float value, Color asking)
        {
            if (figure == null) return;

            if (figure.Group != null)
                figure.Group.alpha = asked || finished || reading.Kind == TutorialStepKind.Intro
                    ? 1f
                    : style.UnaskedAlpha;

            if (figure.Body != null) figure.Body.color = style.ControllerBody;

            for (int i = 0; i < figure.Controls.Length; i++)
            {
                Image control = figure.Controls[i];
                if (control == null) continue;

                bool taught = !finished && asked && i == (int)reading.Control;

                control.color = !taught ? style.ControlIdle
                              : reading.Stage == TutorialStage.Release ? style.Success
                              : Color.Lerp(asking, style.Success, Mathf.Clamp01(value));
            }
        }

        /// <summary>
        /// Stand the rig's own controller models on the card and turn, colour and name them for
        /// this step. False when there are no models to stand there, and the card draws its own.
        ///
        /// The models are made the first time they are needed and only while playing (or for a
        /// preview): a card standing in a scene in the editor must not put copies of the rig's
        /// controllers into that scene to be saved with it.
        /// </summary>
        private bool DrawPanelModels(ControllerTutorialCardStyle style, in TutorialReading reading,
                                     ControllerTutorialLesson lesson, bool finished, Transform viewer)
        {
            if (!Application.isPlaying && !_preview) return false;

            // A model destroyed from outside (its scene unloaded under it) is built again, not
            // stood on: an empty place with the drawing switched off teaches nothing.
            if (_modelsTried &&
                ((_panelLeft != null && !_panelLeft.IsAlive) || (_panelRight != null && !_panelRight.IsAlive)))
            {
                Debug.LogWarning("[ControllerTutorial] The card's controller models were destroyed " +
                                 "from outside (a scene unloaded under them?). Building them again.", this);

                if (_panelLeft != null) _panelLeft.Destroy();
                if (_panelRight != null) _panelRight.Destroy();
                _panelLeft = null;
                _panelRight = null;
                _modelsTried = false;
                _snap = true;
            }

            if (!_modelsTried)
            {
                IControllerTutorialModels source = ControllerTutorialServices.Models;

                // Not playing, an adapter may simply not have announced itself yet (the order
                // after a script reload is not promised). Ask again next time rather than
                // settling for the drawing.
                if (source == null && !Application.isPlaying) return false;

                _modelsTried = true;

                HideFlags flags = _preview ? HideFlags.HideAndDontSave : HideFlags.None;

                _panelLeft = ControllerPanelModel.Create(TutorialHand.Left, source, style, gameObject.layer, flags, gameObject);
                _panelRight = ControllerPanelModel.Create(TutorialHand.Right, source, style, gameObject.layer, flags, gameObject);

                if (Application.isPlaying)
                    Debug.Log(_panelLeft != null || _panelRight != null
                        ? "[ControllerTutorial] The card is showing the rig's own controller models."
                        : "[ControllerTutorial] No controller model could be copied from the rig, " +
                          "so the card is drawing the controllers.", this);
            }

            if (_panelLeft == null && _panelRight == null) return false;

            // Front view to open and to close; side view for everything about a control.
            bool sideView = !finished && reading.Kind != TutorialStepKind.Intro &&
                            reading.Stage != TutorialStage.Idle;

            // Breathing blue while it is pointed out; filling to the success colour as pressed.
            float breath = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2.4f);
            Color pointing = Color.Lerp(style.ControlHighlight,
                                        Color.Lerp(style.ControlHighlight, Color.white, 0.35f),
                                        _preview ? 0f : breath);

            string label = lesson != null ? lesson.Callout : string.Empty;
            bool released = reading.Stage == TutorialStage.Release;

            DrawPanelModel(_panelLeft, _left, style, sideView, sideView && reading.LeftAsked && lesson != null,
                           reading, reading.LeftValue, pointing, released, label, viewer);
            DrawPanelModel(_panelRight, _right, style, sideView, sideView && reading.RightAsked && lesson != null,
                           reading, reading.RightValue, pointing, released, label, viewer);

            LightModels(style);

            _modelsShown = true;
            _snap = false;
            return true;
        }

        /// <summary>
        /// Hold a small lamp in front of the models.
        ///
        /// ⚠ WITHOUT IT THE MODELS CAN BE BLACK. They are lit geometry, and a room whose light
        /// is all baked, with no light probes, gives nothing to an object that was not there
        /// when it was baked. That is invisible in any picture taken under a lamp of its own,
        /// and obvious in the headset.
        ///
        /// It is a point light with a short reach rather than a directional one: a directional
        /// light would become the scene's main light and relight the whole room. This one
        /// reaches the models and stops.
        /// </summary>
        private void LightModels(ControllerTutorialCardStyle style)
        {
            if (style.DisplayLightIntensity <= 0f)
            {
                if (_displayLight != null) _displayLight.enabled = false;
                return;
            }

            if (_displayLight == null)
            {
                var go = new GameObject("ControllerTutorial Display Light");
                go.hideFlags = _preview ? HideFlags.HideAndDontSave : HideFlags.None;
                TutorialSceneHome.Adopt(go, gameObject);

                _displayLight = go.AddComponent<Light>();
                _displayLight.type = LightType.Point;
                _displayLight.shadows = LightShadows.None;
                _displayLight.color = Color.white;
            }

            _displayLight.intensity = style.DisplayLightIntensity;
            _displayLight.range = style.DisplayLightRange;
            _displayLight.enabled = true;

            // Between the two models, out toward the viewer and a little above, so the faces
            // turned to the wearer are the ones that are lit.
            Transform card = transform;
            Vector3 middle = card.position;

            if (_left.Body != null && _right.Body != null)
            {
                RectTransform a = _left.Body.rectTransform, b = _right.Body.rectTransform;
                middle = (a.TransformPoint(a.rect.center) + b.TransformPoint(b.rect.center)) * 0.5f;
            }

            _displayLight.transform.position =
                middle - card.forward * style.DisplayLightStandOff + card.up * 0.12f;
        }

        private void DrawPanelModel(ControllerPanelModel model, Figure figure,
                                    ControllerTutorialCardStyle style, bool sideView, bool highlighted,
                                    in TutorialReading reading, float value, Color pointing,
                                    bool released, string label, Transform viewer)
        {
            if (model == null || figure == null || figure.Body == null) return;

            Color color = released ? style.Success : Color.Lerp(pointing, style.Success, Mathf.Clamp01(value));

            // The model stands exactly where the drawing of it was.
            model.Draw(figure.Body.rectTransform, style, sideView, highlighted, reading.Control,
                       value, color, label, viewer, _snap);
        }

        private void HidePanelModels()
        {
            if (!_modelsShown) return;

            _modelsShown = false;
            if (_panelLeft != null) _panelLeft.Hide();
            if (_panelRight != null) _panelRight.Hide();
            if (_displayLight != null) _displayLight.enabled = false;
        }

        /// <summary>The card's own drawing of each controller, on or off. Its LEFT / RIGHT
        /// labels stay either way: they name the models that stand in its place.</summary>
        private void ShowDrawnControllers(bool visible)
        {
            ShowArt(_left, visible);
            ShowArt(_right, visible);
        }

        private static void ShowArt(Figure figure, bool visible)
        {
            if (figure == null || figure.Body == null) return;

            GameObject art = figure.Body.transform.parent.gameObject;
            if (art.activeSelf != visible) art.SetActive(visible);
        }

        /// <summary>
        /// Put one hand's callout on its button. True when it is on screen, which is what tells
        /// the card the real controller can be looked at.
        /// </summary>
        private bool DrawCallout(ref ControllerCallout callout, TutorialHand hand,
                                 ControllerTutorialCardStyle style, in TutorialReading reading,
                                 ControllerTutorialLesson lesson, Transform viewer, bool asked,
                                 float value, Color asking)
        {
            Transform anchor = null;
            bool found = asked && _controllers.TryGetAnchor(hand, reading.Control, out anchor);

            if (!found)
            {
                if (callout != null) callout.Hide();
                return false;
            }

            if (callout == null)
                callout = new ControllerCallout("ControllerTutorial Callout (" + hand + ")",
                                                hand == TutorialHand.Left ? -1f : 1f, style,
                                                gameObject.layer, owner: gameObject);

            Color ring = reading.Stage == TutorialStage.Release ? style.Success
                       : Color.Lerp(asking, style.Success, Mathf.Clamp01(value));

            callout.Draw(anchor, viewer, lesson.Callout, ring);
            return true;
        }

        /// <summary>Swap the drawn controllers for the "look at your hand" line, or back.</summary>
        private void ShowInHand(bool inHand, in TutorialReading reading)
        {
            if (inHand != _inHand)
            {
                _inHand = inHand;
                _hintStep = int.MinValue;

                if (Application.isPlaying)
                    Debug.Log(inHand
                        ? "[ControllerTutorial] Pointing at the real controller in the wearer's hand."
                        : "[ControllerTutorial] No button found on a controller model right " +
                          "now, so the card is drawing the controllers.", this);

                SetActive(_left.Group, !inHand);
                SetActive(_right.Group, !inHand);
                if (_lookHint != null) _lookHint.gameObject.SetActive(inHand);
            }

            if (!inHand || _lookHint == null || _profile == null) return;
            if (_hintStep == reading.StepIndex) return;

            _hintStep = reading.StepIndex;
            _lookHint.text = _profile.LookHintFor(reading);
        }

        private static void SetActive(Component component, bool active)
        {
            if (component != null && component.gameObject.activeSelf != active)
                component.gameObject.SetActive(active);
        }

        private void HideCallouts()
        {
            if (_calloutLeft != null) _calloutLeft.Hide();
            if (_calloutRight != null) _calloutRight.Hide();
        }

        private void DestroyCallouts()
        {
            if (_calloutLeft != null) _calloutLeft.Destroy();
            if (_calloutRight != null) _calloutRight.Destroy();

            _calloutLeft = null;
            _calloutRight = null;
        }

        private void EnsureDots(int count, ControllerTutorialCardStyle style)
        {
            if (_dotRow == null) return;

            bool changed = false;

            while (_dots.Count < count)
            {
                Image dot = NewImage("Dot", _dotRow, style.Track);
                dot.sprite = ControllerDiagramPainter.Disc;
                _dots.Add(dot);
                changed = true;
            }

            for (int i = 0; i < _dots.Count; i++)
            {
                if (_dots[i] == null) continue;

                bool wanted = i < count;
                if (_dots[i].gameObject.activeSelf != wanted)
                {
                    _dots[i].gameObject.SetActive(wanted);
                    changed = true;
                }
            }

            if (!changed) return;

            float total = count * DotSize + Mathf.Max(0, count - 1) * DotGap;

            for (int i = 0; i < count && i < _dots.Count; i++)
            {
                if (_dots[i] == null) continue;

                RectTransform rt = _dots[i].rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(DotSize, DotSize);
                rt.anchoredPosition = new Vector2(
                    -total * 0.5f + DotSize * 0.5f + i * (DotSize + DotGap), 0f);
            }
        }

        /// <summary>
        /// Give every image its drawn sprite. Called whenever the card comes on, because the
        /// sprites are made in memory and a saved scene holds none of them.
        /// </summary>
        private void BindSprites()
        {
            foreach (Image image in _roundedImages)
            {
                if (image == null) continue;

                image.sprite = ControllerDiagramPainter.RoundedRect;
                image.type = Image.Type.Sliced;
            }

            foreach (Image dot in _dots)
                if (dot != null) dot.sprite = ControllerDiagramPainter.Disc;

            BindFigure(_left);
            BindFigure(_right);
        }

        private static void BindFigure(Figure figure)
        {
            if (figure == null) return;

            if (figure.Body != null) figure.Body.sprite = ControllerDiagramPainter.Body;

            for (int i = 0; i < figure.Controls.Length; i++)
                if (figure.Controls[i] != null)
                    figure.Controls[i].sprite = ControllerDiagramPainter.Control((TutorialControl)i);
        }

        private void ForgetShown()
        {
            _shownLesson = int.MinValue;
            _shownStep = int.MinValue;
            _shownStepCount = int.MinValue;
            _shownFinished = false;
            _shownStatus = null;
        }

        private static void SetText(TMP_Text text, string value)
        {
            if (text != null) text.text = value ?? string.Empty;
        }

        // ── Building ────────────────────────────────────────────────────────────

        private const float CardWidth = 860f;
        private const float CardHeight = 648f;
        private const float Pad = 48f;
        private const float ContentWidth = CardWidth - Pad * 2f;
        private const float TopRule = 8f;

        private const float FigureWidth = 160f;
        private const float FigureHeight = 240f;
        private const float FigureGap = 80f;
        private const float FigureTop = 236f;
        private const float LabelHeight = 30f;

        private const float DotSize = 14f;
        private const float DotGap = 12f;

        /// <summary>
        /// Build the whole card as a child of <paramref name="parent"/> and return it, drawn in
        /// its opening state. Runs in the editor and in play.
        /// </summary>
        /// <param name="profile">Whose first lesson to draw. Null draws the built-in lessons.</param>
        /// <param name="style">The look. Null uses the built-in light style.</param>
        public static ControllerTutorialCard Build(Transform parent, ControllerTutorialProfile profile,
                                                   ControllerTutorialCardStyle style)
        {
            var go = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas),
                                    typeof(CanvasScaler));
            if (parent != null)
            {
                go.layer = parent.gameObject.layer;
                go.transform.SetParent(parent, false);
            }

            var card = go.AddComponent<ControllerTutorialCard>();
            card._style = style;
            ControllerTutorialCardStyle look = card.Style;

            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = look.SortingOrder;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 3f;
            scaler.referencePixelsPerUnit = 100f;

            var root = (RectTransform)go.transform;
            root.sizeDelta = new Vector2(CardWidth, CardHeight);
            root.anchoredPosition3D = Vector3.zero;
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one * look.CanvasScale;

            TMP_FontAsset body = look.BodyFont != null ? look.BodyFont : TMP_Settings.defaultFontAsset;
            TMP_FontAsset heading = look.HeadingFont != null ? look.HeadingFont : body;
            FontStyles headingStyle = look.HeadingFont != null ? FontStyles.Normal : FontStyles.Bold;

            if (body == null)
                Debug.LogError("[ControllerTutorial] No font: the card style names none and " +
                               "TextMesh Pro has no default font asset (import TMP Essential " +
                               "Resources). The card is built, and its text will not draw.", go);

            // Drawn first is drawn behind: a canvas writes no depth.
            var rounded = new List<Image>();

            Image edge = NewImage("Edge", root, look.CardEdge);
            Stretch(edge.rectTransform, -2f, -2f, -2f, -2f);
            rounded.Add(edge);

            // The accent shows as a band along the top because the face is inset from it.
            Image rule = NewImage("TopRule", root, look.Accent);
            Stretch(rule.rectTransform, 0f, 0f, 0f, 0f);
            rounded.Add(rule);

            Image face = NewImage("Face", root, look.CardGround);
            Stretch(face.rectTransform, 0f, TopRule, 0f, 0f);
            rounded.Add(face);

            card._heading = NewText("Heading", root, heading, headingStyle, 20f, look.TextMuted,
                                    TextAlignmentOptions.Left, Pad, 36f, 520f, 28f);
            card._heading.characterSpacing = 6f;

            card._counter = NewText("Counter", root, heading, headingStyle, 20f, look.TextMuted,
                                    TextAlignmentOptions.Right, CardWidth - Pad - 240f, 36f, 240f, 28f);
            card._counter.characterSpacing = 6f;

            card._title = NewText("Title", root, heading, headingStyle, 46f, look.TextPrimary,
                                  TextAlignmentOptions.Left, Pad, 70f, ContentWidth, 60f);

            card._instruction = NewText("Instruction", root, body, FontStyles.Normal, 27f,
                                        look.TextBody, TextAlignmentOptions.TopLeft,
                                        Pad, 136f, ContentWidth, 88f);
            card._instruction.textWrappingMode = TextWrappingModes.Normal;

            float leftX = CardWidth * 0.5f - FigureGap * 0.5f - FigureWidth;
            float rightX = CardWidth * 0.5f + FigureGap * 0.5f;

            // The drawing faces right. Mirrored for the left hand, so each trigger points
            // outward, as the wearer's own index fingers do.
            card._left = NewFigure("LeftController", root, look, heading, headingStyle, leftX, true);
            card._right = NewFigure("RightController", root, look, heading, headingStyle, rightX, false);

            // Stands where the two drawn controllers stand, and replaces them when the real
            // one is visible in the wearer's hand. Off until then.
            card._lookHint = NewText("LookHint", root, heading, headingStyle, 36f, look.TextPrimary,
                                     TextAlignmentOptions.Center, Pad, FigureTop + 96f,
                                     ContentWidth, 56f);
            card._lookHint.gameObject.SetActive(false);

            card._status = NewText("Status", root, heading, headingStyle, 30f, look.Accent,
                                   TextAlignmentOptions.Center, Pad, 522f, ContentWidth, 40f);

            const float barWidth = 420f;
            Image track = NewImage("HoldBar", root, look.Track);
            Place(track.rectTransform, (CardWidth - barWidth) * 0.5f, 572f, barWidth, 10f);
            rounded.Add(track);
            card._holdBar = track.gameObject;

            Image fill = NewImage("Fill", track.rectTransform, look.Accent);
            RectTransform fillRT = fill.rectTransform;
            fillRT.anchorMin = Vector2.zero;
            fillRT.anchorMax = new Vector2(0f, 1f);
            fillRT.offsetMin = fillRT.offsetMax = Vector2.zero;
            rounded.Add(fill);
            card._holdFill = fillRT;
            card._holdFillImage = fill;

            var dots = new GameObject("Steps", typeof(RectTransform));
            dots.layer = go.layer;
            dots.transform.SetParent(root, false);
            card._dotRow = (RectTransform)dots.transform;
            Place(card._dotRow, Pad, 598f, ContentWidth, DotSize);

            // The way out, bottom right: the words, and a bar that fills while it is held.
            var skip = new GameObject("Skip", typeof(RectTransform));
            skip.layer = go.layer;
            skip.transform.SetParent(root, false);
            Stretch((RectTransform)skip.transform, 0f, 0f, 0f, 0f);
            card._skipRoot = skip;

            const float skipWidth = 230f;
            card._skipLabel = NewText("SkipLabel", (RectTransform)skip.transform, body,
                                      FontStyles.Normal, 18f, look.TextMuted,
                                      TextAlignmentOptions.Right, CardWidth - Pad - skipWidth,
                                      590f, skipWidth, 24f);

            Image skipTrack = NewImage("SkipBar", (RectTransform)skip.transform, look.Track);
            Place(skipTrack.rectTransform, CardWidth - Pad - 150f, 620f, 150f, 5f);
            rounded.Add(skipTrack);

            Image skipFill = NewImage("Fill", skipTrack.rectTransform, look.TextMuted);
            RectTransform skipFillRT = skipFill.rectTransform;
            skipFillRT.anchorMin = Vector2.zero;
            skipFillRT.anchorMax = new Vector2(0f, 1f);
            skipFillRT.offsetMin = skipFillRT.offsetMax = Vector2.zero;
            rounded.Add(skipFill);
            card._skipFill = skipFillRT;

            card._roundedImages = rounded.ToArray();
            card.BindSprites();
            card.DrawOpening(profile);
            return card;
        }

        /// <summary>
        /// Draw the first step of the first lesson, so a card standing in a scene shows what it
        /// will look like rather than five empty text boxes.
        /// </summary>
        private void DrawOpening(ControllerTutorialProfile profile)
        {
            ControllerTutorialProfile source = profile;
            bool temporary = source == null;
            if (temporary) source = ScriptableObject.CreateInstance<ControllerTutorialProfile>();

            var session = new ControllerTutorialSession(source.Lessons, source.PressThreshold,
                                                        source.ReleaseThreshold, false,
                                                        source.SkipHoldSeconds, source.IntroSeconds,
                                                        source.DemoSeconds, source.PressToContinueAfter);
            session.Begin();

            TutorialReading reading = session.Reading;

            // While playing this is the runtime fallback, about to be shown properly; the
            // models are made then. While not playing, DrawInEditor adds them.
            Show(source);
            Render(reading, source.LessonFor(reading), source.StatusFor(reading));

            // The tutorial hands its own profile over when it begins.
            _profile = null;
            ForgetShown();

            if (!temporary) return;

            if (Application.isPlaying) Destroy(source);
            else DestroyImmediate(source);
        }

        private static Figure NewFigure(string name, RectTransform parent,
                                        ControllerTutorialCardStyle look, TMP_FontAsset font,
                                        FontStyles fontStyle, float x, bool mirrored)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);

            var rt = (RectTransform)go.transform;
            Place(rt, x, FigureTop, FigureWidth, FigureHeight + LabelHeight);

            var group = go.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            var art = new GameObject("Art", typeof(RectTransform));
            art.layer = go.layer;
            art.transform.SetParent(rt, false);

            var artRT = (RectTransform)art.transform;
            Place(artRT, 0f, 0f, FigureWidth, FigureHeight);

            // Mirrored about its own centre, which is why the pivot is moved there first.
            artRT.pivot = new Vector2(0.5f, 0.5f);
            artRT.anchoredPosition = new Vector2(FigureWidth * 0.5f, -FigureHeight * 0.5f);
            if (mirrored) artRT.localScale = new Vector3(-1f, 1f, 1f);

            var figure = new Figure { Group = group };

            figure.Body = NewImage("Body", artRT, look.ControllerBody);
            Stretch(figure.Body.rectTransform, 0f, 0f, 0f, 0f);

            figure.Controls = new Image[TutorialControls.Count];
            for (int i = 0; i < figure.Controls.Length; i++)
            {
                figure.Controls[i] = NewImage(((TutorialControl)i).ToString(), artRT, look.ControlIdle);
                Stretch(figure.Controls[i].rectTransform, 0f, 0f, 0f, 0f);
            }

            figure.Label = NewText("Label", rt, font, fontStyle, 20f, look.TextMuted,
                                   TextAlignmentOptions.Center, 0f, FigureHeight + 4f,
                                   FigureWidth, LabelHeight - 4f);
            figure.Label.characterSpacing = 6f;
            return figure;
        }

        private static Image NewImage(string name, RectTransform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);

            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text NewText(string name, RectTransform parent, TMP_FontAsset font,
                                        FontStyles fontStyle, float size, Color color,
                                        TextAlignmentOptions alignment, float x, float y,
                                        float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);

            var text = go.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.fontStyle = fontStyle;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            text.text = string.Empty;

            Place(text.rectTransform, x, y, width, height);
            return text;
        }

        /// <summary>Place a rect by its top-left corner, measured down from the parent's.</summary>
        private static void Place(RectTransform rt, float x, float y, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(x, -y);
        }

        /// <summary>Fill the parent, inset by these margins. A negative margin outsets.</summary>
        private static void Stretch(RectTransform rt, float left, float top, float right, float bottom)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }
    }
}
