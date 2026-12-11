using System;
using UnityEngine;
using UnityEngine.Events;

namespace ControllerTutorialKit
{
    /// <summary>
    /// A hands-on controller tutorial: it asks the wearer to press each control in turn, watches
    /// them do it, and says when they are done.
    ///
    /// <b>Drop it on an object and press Play.</b> With nothing assigned it runs the default
    /// trigger and grab lessons, reads the controllers through whichever input adapter
    /// registered itself, builds its own card through whichever view adapter registered
    /// itself, and stands in front of the viewer.
    ///
    /// <b>ARMING IS <c>enabled</c>.</b> Enabling the component begins the tutorial; disabling it
    /// stops and hides it. A host that runs the tutorial as one screen of a longer flow authors
    /// the component DISABLED, subscribes to <see cref="Completed"/>, then enables it.
    ///
    /// <b>IT NEVER STRANDS WHOEVER IS WAITING ON IT.</b> If no input adapter exists, no step
    /// could ever be performed, so it says so as an error and completes with
    /// <see cref="TutorialOutcome.NoInput"/> rather than sit on screen for ever.
    ///
    /// The rules are <see cref="ControllerTutorialSession"/>; this component is the loop around
    /// them. It decides nothing about how the tutorial looks.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Controller Tutorial Kit/Controller Tutorial")]
    public class ControllerTutorial : MonoBehaviour
    {
        [Header("Content")]
        [Tooltip("The lessons and the words. Left empty, the built-in trigger and grab lessons run.")]
        [SerializeField] private ControllerTutorialProfile _profile;

        [Header("Behaviour")]
        [Tooltip("Begin when this component is enabled. Untick to begin only when something " +
                 "calls Begin().")]
        [SerializeField] private bool _beginOnEnable = true;

        [Tooltip("Where the tutorial stands when it begins. As Authored is for a host that has " +
                 "already placed it.")]
        [SerializeField] private TutorialPlacement _placement = TutorialPlacement.InFrontOfViewer;

        [Tooltip("Whose eyes 'in front of' is measured from. Left empty, the main camera.")]
        [SerializeField] private Transform _viewer;

        [Tooltip("Switch this component off by itself a moment after the tutorial ends (the " +
                 "profile's Done Linger Seconds). Untick when a host takes it down.")]
        [SerializeField] private bool _disableWhenDone = true;

        [Header("Events")]
        [SerializeField] private UnityEvent _onStepCompleted = new UnityEvent();
        [SerializeField] private UnityEvent _onCompleted = new UnityEvent();

        /// <summary>Raised when a step's press (and hold) is completed.</summary>
        public event Action<TutorialReading> StepCompleted;

        /// <summary>Raised when the tutorial moves on to another lesson.</summary>
        public event Action<ControllerTutorialLesson> LessonChanged;

        /// <summary>Raised once per run, when the tutorial is over, with the reason.</summary>
        public event Action<TutorialOutcome> Completed;

        /// <summary>True from <see cref="Begin"/> until the tutorial is over.</summary>
        public bool IsRunning { get; private set; }

        /// <summary>True once a run has ended, until the next one begins.</summary>
        public bool IsComplete { get; private set; }

        /// <summary>How the last run ended.</summary>
        public TutorialOutcome Outcome { get; private set; }

        /// <summary>The state as of the last frame.</summary>
        public TutorialReading Reading => _session != null ? _session.Reading : default;

        /// <summary>The profile in use: the assigned one, or the runtime default.</summary>
        public ControllerTutorialProfile Profile => ResolveProfile();

        private ControllerTutorialSession _session;
        private ControllerTutorialProfile _runtimeProfile;
        private IControllerTutorialInput _input;
        private IControllerTutorialHaptics _haptics;
        private IControllerTutorialView _view;
        private bool _viewSearched;
        private IControllerTutorialControllers _controllers;
        private IControllerTutorialPractice _practice;
        private bool _controllersShown;
        private bool _practiceSpawned;

        private bool _pendingBegin;
        private bool _showingDone;
        private float _disableAt = -1f;
        private readonly float[] _buzzUntil = new float[2];
        private readonly bool[] _buzzing = new bool[2];

        // The status line is rebuilt only when what it says could have changed.
        private string _status = string.Empty;
        private int _statusKey = int.MinValue;

        // ── Overrides ───────────────────────────────────────────────────────────

        /// <summary>Use this input source instead of the registered adapter.</summary>
        public void SetInput(IControllerTutorialInput input) => _input = input;

        /// <summary>Use this motor instead of the registered adapter.</summary>
        public void SetHaptics(IControllerTutorialHaptics haptics) => _haptics = haptics;

        /// <summary>Use these in-hand controllers instead of the registered adapter.</summary>
        public void SetControllers(IControllerTutorialControllers controllers) => _controllers = controllers;

        /// <summary>Use this practice object instead of the registered adapter.</summary>
        public void SetPractice(IControllerTutorialPractice practice) => _practice = practice;

        /// <summary>Use this view instead of one found or built.</summary>
        public void SetView(IControllerTutorialView view)
        {
            _view = view;
            _viewSearched = true;
        }

        // ── Lifecycle ───────────────────────────────────────────────────────────

        private void Awake()
        {
            // A card authored in the scene stays off screen until the tutorial begins. Awake
            // also runs on a component whose box is unticked, and that is wanted here: a
            // tutorial that is not running must not leave its card in the room.
            IControllerTutorialView authored = FindAuthoredView();
            if (authored != null) authored.Hide();
        }

        private void OnEnable()
        {
            // Deferred to the first Update: on the frame a scene loads, the viewer's camera and
            // the rest of the rig may not have woken yet.
            _pendingBegin = _beginOnEnable;
        }

        private void OnDisable()
        {
            _pendingBegin = false;
            _showingDone = false;
            _disableAt = -1f;
            IsRunning = false;

            StopMotors();
            EndPractice();
            RestoreControllers();
            if (_view != null) _view.Hide();
        }

        private void OnDestroy()
        {
            if (_runtimeProfile == null) return;

            if (Application.isPlaying) Destroy(_runtimeProfile);
            else DestroyImmediate(_runtimeProfile);
        }

        private void Update()
        {
            if (_pendingBegin)
            {
                _pendingBegin = false;
                Begin();
            }

            TickMotors();

            if (IsRunning) Step();
            else if (_showingDone) Draw();

            if (_disableAt >= 0f && Time.unscaledTime >= _disableAt)
            {
                _disableAt = -1f;
                enabled = false;
            }
        }

        // ── Running ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Start the tutorial from its first lesson. Ignored while one is running. Safe to call
        /// again after a run has ended: it replays.
        /// </summary>
        public void Begin()
        {
            if (IsRunning) return;

            if (!isActiveAndEnabled)
            {
                Debug.LogWarning("[ControllerTutorial] Begin() was called on a disabled " +
                                 "component. Enable it instead: enabling is what begins it.", this);
                return;
            }

            ControllerTutorialProfile profile = ResolveProfile();

            IsComplete = false;
            _showingDone = false;
            _disableAt = -1f;
            _statusKey = int.MinValue;
            if (_practice == null) _practice = ControllerTutorialServices.Practice;
            if (_controllers == null) _controllers = ControllerTutorialServices.Controllers;

            _session = new ControllerTutorialSession(profile.Lessons, profile.PressThreshold,
                                                     profile.ReleaseThreshold, _practice != null,
                                                     profile.SkipHoldSeconds, profile.IntroSeconds,
                                                     profile.DemoSeconds, profile.PressToContinueAfter);

            if (profile.RememberCompletion && PlayerPrefs.GetInt(profile.CompletionKey, 0) == 1)
            {
                Debug.Log("[ControllerTutorial] Already completed on this device (the profile " +
                          "remembers completion), so it is passed through.", this);
                End(TutorialOutcome.AlreadyCompleted);
                return;
            }

            if (_input == null) _input = ControllerTutorialServices.Input;
            if (_haptics == null) _haptics = ControllerTutorialServices.Haptics;

            if (_input == null)
            {
                Debug.LogError("[ControllerTutorial] No input source: no adapter registered one " +
                               "and none was given through SetInput. No step could ever be " +
                               "performed, so the tutorial is ended now rather than left on " +
                               "screen. Registered: " + ControllerTutorialServices.Describe(), this);
                End(TutorialOutcome.NoInput);
                return;
            }

            ResolveView(profile);
            if (_placement == TutorialPlacement.InFrontOfViewer) PlaceInFrontOfViewer(profile);

            _session.Begin();
            IsRunning = true;

            // The real controllers come up before the view is told about them, so its first
            // frame can already point at a button.
            _controllersShown = profile.InHandCallouts && _controllers != null && _controllers.Show();

            if (_view != null)
            {
                _view.Show(profile);
                _view.BindControllers(_controllersShown ? _controllers : null);
            }

            Draw();

            // One line a reader of a device log can find: which of the optional halves are live.
            Debug.Log("[ControllerTutorial] Begun | " + _session.StepCount + " step(s) | in-hand " +
                      "controllers: " + (_controllersShown ? "shown" : "no") +
                      " | models for the card: " + (ControllerTutorialServices.Models != null ? "yes" : "none, drawn") +
                      " | practice object: " + (_practice != null ? "yes" : "none, presses only") +
                      " | view: " + (_view != null ? "yes" : "NONE") +
                      " | skip: " + (profile.SkipHoldSeconds > 0f
                          ? "hold " + profile.SkipControl + " " + profile.SkipHoldSeconds.ToString("0.0") + " s"
                          : "off"), this);

            if (_session.IsFinished)
            {
                Debug.LogWarning("[ControllerTutorial] The profile has no lessons, so there is " +
                                 "nothing to teach.", this);
                End(TutorialOutcome.Finished);
            }
        }

        /// <summary>End the tutorial now, as if the wearer had finished it.</summary>
        public void Skip()
        {
            if (IsComplete) return;

            if (_session == null)
            {
                ControllerTutorialProfile profile = ResolveProfile();
                _session = new ControllerTutorialSession(profile.Lessons, profile.PressThreshold,
                                                         profile.ReleaseThreshold);
            }

            _pendingBegin = false;
            _session.Skip();
            End(TutorialOutcome.Skipped);
        }

        /// <summary>Forget that this device completed the tutorial.</summary>
        public void ForgetCompletion() => PlayerPrefs.DeleteKey(ResolveProfile().CompletionKey);

        private void Step()
        {
            TutorialControl control = _session.CurrentControl;

            ControllerTutorialProfile profile = ResolveProfile();
            bool leftConnected = _input.IsConnected(TutorialHand.Left);
            bool rightConnected = _input.IsConnected(TutorialHand.Right);

            bool skipHeld = profile.SkipHoldSeconds > 0f &&
                ((leftConnected && _input.Read(TutorialHand.Left, profile.SkipControl) >= 0.5f) ||
                 (rightConnected && _input.Read(TutorialHand.Right, profile.SkipControl) >= 0.5f));

            UpdatePractice(profile);

            var input = new TutorialInput(
                leftConnected,
                rightConnected,
                _input.Read(TutorialHand.Left, control),
                _input.Read(TutorialHand.Right, control),
                _practiceSpawned && _practice.IsHeld,
                skipHeld,
                AnyPressed(profile, leftConnected, rightConnected));

            TutorialReading before = _session.Reading;
            TutorialEvents events = _session.Tick(input, Time.unscaledDeltaTime);
            TutorialReading now = _session.Reading;

            if ((events & TutorialEvents.Skipped) != 0)
            {
                Debug.Log("[ControllerTutorial] Skipped by the wearer (skip control held).", this);
                End(TutorialOutcome.Skipped);
                return;
            }

            if ((events & TutorialEvents.StepCompleted) != 0)
            {
                Buzz(before, input);
                StepCompleted?.Invoke(now);
                _onStepCompleted.Invoke();
            }

            if ((events & TutorialEvents.LessonChanged) != 0)
                LessonChanged?.Invoke(ResolveProfile().LessonFor(now));

            Draw();

            if ((events & TutorialEvents.Finished) != 0) End(TutorialOutcome.Finished);
        }

        /// <summary>Is any control down on either hand? What "press any button" listens for.</summary>
        private bool AnyPressed(ControllerTutorialProfile profile, bool leftConnected, bool rightConnected)
        {
            for (int i = 0; i < TutorialControls.Count; i++)
            {
                var control = (TutorialControl)i;

                if (leftConnected && _input.Read(TutorialHand.Left, control) >= profile.PressThreshold) return true;
                if (rightConnected && _input.Read(TutorialHand.Right, control) >= profile.PressThreshold) return true;
            }

            return false;
        }

        private void End(TutorialOutcome outcome)
        {
            ControllerTutorialProfile profile = ResolveProfile();

            IsRunning = false;
            IsComplete = true;
            Outcome = outcome;

            EndPractice();

            // A run the wearer finished keeps the controllers up behind its "done" card; any
            // other ending has nothing more to show on them.
            if (outcome != TutorialOutcome.Finished) RestoreControllers();

            if (outcome == TutorialOutcome.Finished && profile.RememberCompletion)
            {
                PlayerPrefs.SetInt(profile.CompletionKey, 1);
                PlayerPrefs.Save();
            }

            // Only a tutorial the wearer actually finished has a "done" card worth holding up.
            bool linger = outcome == TutorialOutcome.Finished && _view != null;
            _showingDone = linger;

            if (linger) Draw();
            else if (_view != null) _view.Hide();

            if (_disableWhenDone)
                _disableAt = Time.unscaledTime + (linger ? profile.DoneLingerSeconds : 0f);

            Completed?.Invoke(outcome);
            _onCompleted.Invoke();
        }

        private void Draw()
        {
            if (_view == null || _session == null) return;

            ControllerTutorialProfile profile = ResolveProfile();
            TutorialReading reading = _session.Reading;

            int key = ((int)reading.Stage) | (reading.StepIndex << 4) |
                      (reading.LeftMissing ? 1 << 20 : 0) | (reading.RightMissing ? 1 << 21 : 0);

            if (key != _statusKey)
            {
                _statusKey = key;
                _status = profile.StatusFor(reading);
            }

            _view.Render(reading, profile.LessonFor(reading), _status);
        }

        // ── Resolving ───────────────────────────────────────────────────────────

        private ControllerTutorialProfile ResolveProfile()
        {
            if (_profile != null) return _profile;

            if (_runtimeProfile == null)
            {
                _runtimeProfile = ScriptableObject.CreateInstance<ControllerTutorialProfile>();
                _runtimeProfile.hideFlags = HideFlags.HideAndDontSave;
            }

            return _runtimeProfile;
        }

        private IControllerTutorialView FindAuthoredView()
        {
            if (_viewSearched) return _view;

            _viewSearched = true;
            _view = GetComponentInChildren<IControllerTutorialView>(true);
            return _view;
        }

        private void ResolveView(ControllerTutorialProfile profile)
        {
            if (FindAuthoredView() != null) return;

            if (ControllerTutorialServices.ViewFactory != null)
                _view = ControllerTutorialServices.ViewFactory(transform, profile);

            if (_view == null)
                Debug.LogError("[ControllerTutorial] Nothing to draw the tutorial with: there is " +
                               "no view under this object and no view adapter registered one. " +
                               "It will run, and nobody will see it. Registered: " +
                               ControllerTutorialServices.Describe(), this);
        }

        private void PlaceInFrontOfViewer(ControllerTutorialProfile profile)
        {
            Transform viewer = _viewer;
            if (viewer == null && Camera.main != null) viewer = Camera.main.transform;

            if (viewer == null)
            {
                Debug.LogWarning("[ControllerTutorial] No viewer and no main camera, so the " +
                                 "tutorial is left where the scene has it.", this);
                return;
            }

            Vector3 forward = viewer.forward;
            forward.y = 0f;

            // Looking straight up or down leaves no bearing to stand on.
            if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward;
            forward.Normalize();

            Vector3 position = viewer.position + forward * profile.Distance;
            position.y = viewer.position.y + profile.HeightOffset;

            // A world-space canvas is read from behind its forward axis, so the card faces the
            // viewer when its forward points AWAY from them.
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.up));
        }

        // ── The real controllers, and the practice object ───────────────────────

        private void RestoreControllers()
        {
            if (!_controllersShown) return;

            _controllersShown = false;
            if (_controllers != null) _controllers.Restore();
        }

        /// <summary>The practice object is in the room for exactly the length of its step.</summary>
        private void UpdatePractice(ControllerTutorialProfile profile)
        {
            bool wanted = _practice != null && _session.IsPractice;

            if (wanted && !_practiceSpawned)
            {
                _practice.Spawn(PracticePosition(profile), profile.PracticeRadius,
                                profile.PracticeColor, profile.PracticeMaterial);
                _practiceSpawned = true;
            }
            else if (!wanted && _practiceSpawned)
            {
                EndPractice();
            }
        }

        private void EndPractice()
        {
            if (!_practiceSpawned) return;

            _practiceSpawned = false;
            if (_practice != null) _practice.Despawn();
        }

        // In front of the viewer and below the eyes: within reach, and clear of the card.
        private Vector3 PracticePosition(ControllerTutorialProfile profile)
        {
            Transform viewer = _viewer;
            if (viewer == null && Camera.main != null) viewer = Camera.main.transform;
            if (viewer == null) return transform.position;

            Vector3 forward = viewer.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward;
            forward.Normalize();

            return viewer.position + forward * profile.PracticeDistance +
                   Vector3.down * profile.PracticeDrop;
        }

        // ── Motors ──────────────────────────────────────────────────────────────

        private void Buzz(in TutorialReading step, in TutorialInput input)
        {
            ControllerTutorialProfile profile = ResolveProfile();
            if (_haptics == null || !profile.Haptics) return;

            // Letting go of the practice object is felt in both hands: it is not known which held it.
            if (step.IsPractice)
            {
                Buzz(TutorialHand.Left, profile);
                Buzz(TutorialHand.Right, profile);
                return;
            }

            float press = profile.PressThreshold;

            // Either hand: tick the one that did it, not both.
            bool left = step.LeftAsked && (!step.EitherHand || input.Left >= press);
            bool right = step.RightAsked && (!step.EitherHand || input.Right >= press);

            if (left) Buzz(TutorialHand.Left, profile);
            if (right) Buzz(TutorialHand.Right, profile);
        }

        private void Buzz(TutorialHand hand, ControllerTutorialProfile profile)
        {
            int i = (int)hand;
            _buzzing[i] = true;
            _buzzUntil[i] = Time.unscaledTime + profile.HapticSeconds;
            _haptics.SetVibration(hand, profile.HapticStrength);
        }

        // A motor told to run keeps running until it is told to stop.
        private void TickMotors()
        {
            for (int i = 0; i < 2; i++)
            {
                if (!_buzzing[i] || Time.unscaledTime < _buzzUntil[i]) continue;

                _buzzing[i] = false;
                if (_haptics != null) _haptics.SetVibration((TutorialHand)i, 0f);
            }
        }

        private void StopMotors()
        {
            for (int i = 0; i < 2; i++)
            {
                if (!_buzzing[i]) continue;

                _buzzing[i] = false;
                if (_haptics != null) _haptics.SetVibration((TutorialHand)i, 0f);
            }
        }
    }
}
