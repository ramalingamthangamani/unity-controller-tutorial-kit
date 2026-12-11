using System.Collections.Generic;
using UnityEngine;

namespace ControllerTutorialKit
{
    /// <summary>
    /// Everything about a tutorial that is content rather than code: the lessons, the words on
    /// the card, the press thresholds, and whether it is shown again on the next launch.
    ///
    /// With no asset assigned, <see cref="ControllerTutorial"/> runs on an instance of this
    /// class made at runtime, so the field initialisers below are the defaults: a trigger
    /// lesson and a grab lesson, each hand in turn.
    ///
    /// How the card LOOKS (font, colours) is not here. That belongs to whichever view draws it,
    /// because this assembly names no UI framework.
    /// </summary>
    [CreateAssetMenu(fileName = "ControllerTutorialProfile",
                     menuName = "Controller Tutorial Kit/Tutorial Profile")]
    public class ControllerTutorialProfile : ScriptableObject
    {
        [Header("Lessons")]
        [Tooltip("What is taught, in order. Each lesson is one control.")]
        [SerializeField] private List<ControllerTutorialLesson> _lessons = new List<ControllerTutorialLesson>
        {
            new ControllerTutorialLesson(
                "trigger", "The trigger",
                "Press the trigger with your index finger. It selects things, and it runs a tool you are holding.",
                TutorialControl.IndexTrigger, TutorialHands.EachInTurn, 0f,
                "TRIGGER"),

            new ControllerTutorialLesson(
                "grab", "The grab button",
                "Press and hold the grab button with your middle finger to pick something up. Let go to put it down.",
                TutorialControl.Grip, TutorialHands.EachInTurn, 1f,
                "GRAB BUTTON", TutorialPractice.GrabObject)
        };

        [Header("Showing before asking")]
        [Tooltip("Seconds the opening is up: both controllers shown, nothing asked. 0 leaves it out.")]
        [SerializeField, Range(0f, 10f)] private float _introSeconds = 3.5f;

        [Tooltip("Seconds each control is pointed out and named on both controllers before " +
                 "anything is asked. 0 leaves the demonstrations out and goes straight to pressing.")]
        [SerializeField, Range(0f, 10f)] private float _demoSeconds = 5f;

        [Tooltip("The wearer moves on from each of those by pressing any button, in their own " +
                 "time. Untick to have them move on by themselves after the seconds above.")]
        [SerializeField] private bool _pressToContinue = true;

        [Tooltip("Seconds a card must have been up before a press moves on. Long enough that a " +
                 "button already on its way down does not flick past a card nobody has read.")]
        [SerializeField, Range(0f, 3f)] private float _pressToContinueAfter = 0.8f;

        [Tooltip("Shown under a card that is waiting for a press.")]
        [SerializeField] private string _continuePrompt = "Press any button to continue";

        [Tooltip("The heading of the opening.")]
        [SerializeField] private string _introTitle = "Your controllers";

        [Tooltip("The line under it.")]
        [SerializeField, TextArea(2, 4)] private string _introDetail =
            "You are holding one of these in each hand. Watch where the buttons are.";

        [Tooltip("Shown while a control is being pointed out.")]
        [SerializeField] private string _demoPrompt = "Feel for it under your finger";

        [Tooltip("Also show the real controllers in the wearer's hands and point at the button " +
                 "there. OFF by default: the controllers on the card are the lesson, and a rig " +
                 "that draws hands keeps drawing them.")]
        [SerializeField] private bool _inHandCallouts;

        [Header("Pressing")]
        [Tooltip("How far (0 to 1) a trigger or grab button must be pressed to count.")]
        [SerializeField, Range(0.05f, 1f)] private float _pressThreshold = 0.6f;

        [Tooltip("How far it must come back up to count as let go. Keep it well below the press " +
                 "threshold, so a finger resting at the edge does not flutter between the two.")]
        [SerializeField, Range(0f, 0.9f)] private float _releaseThreshold = 0.2f;

        [Header("Words on the card")]
        [Tooltip("The small heading above every lesson.")]
        [SerializeField] private string _heading = "CONTROLLER TUTORIAL";

        [Tooltip("Shown while waiting for a press. {0} is the hand phrase below.")]
        [SerializeField] private string _pressPrompt = "Press it with {0}";

        [Tooltip("Shown while a hold is being timed.")]
        [SerializeField] private string _holdPrompt = "Keep holding";

        [Tooltip("Shown once a step is done, until the control is let go.")]
        [SerializeField] private string _releasePrompt = "Good. Now let go";

        [Tooltip("Shown when a step needs a controller that is not connected. {0} is LEFT or RIGHT.")]
        [SerializeField] private string _missingPrompt = "Pick up the {0} controller";

        [Tooltip("Shown when no controller is connected at all.")]
        [SerializeField] private string _missingBothPrompt = "Pick up both controllers";

        [SerializeField] private string _leftPhrase = "your left hand";
        [SerializeField] private string _rightPhrase = "your right hand";
        [SerializeField] private string _eitherPhrase = "either hand";
        [SerializeField] private string _bothPhrase = "both hands together";

        [Tooltip("Shown in place of the drawn controllers when the real one is visible in the " +
                 "wearer's hand. {0} is the hand phrase above.")]
        [SerializeField] private string _lookPrompt = "Look at the controller in {0}";

        [Tooltip("Shown in the same place during a practice step.")]
        [SerializeField] private string _practiceLookPrompt = "Reach for the ball in front of you";

        [Tooltip("Shown during a practice step, before the object is picked up.")]
        [SerializeField] private string _practicePickUpPrompt = "Now pick up the ball with the grab button";

        [Tooltip("Shown during a practice step, while the object is in the hand.")]
        [SerializeField] private string _practiceLetGoPrompt = "Good. Let go to drop it";

        [Tooltip("The label under the left controller, and the word used in the missing prompt.")]
        [SerializeField] private string _leftName = "LEFT";

        [SerializeField] private string _rightName = "RIGHT";

        [Tooltip("The heading once every lesson is done.")]
        [SerializeField] private string _doneTitle = "You are ready";

        [Tooltip("The line under it.")]
        [SerializeField, TextArea(2, 4)] private string _doneDetail =
            "Trigger to select and to run a tool. Grab button to pick up and hold.";

        [Header("Skipping")]
        [Tooltip("The control the wearer holds to leave the tutorial. On Meta controllers the " +
                 "primary button is A on the right and X on the left.")]
        [SerializeField] private TutorialControl _skipControl = TutorialControl.PrimaryButton;

        [Tooltip("Seconds it must be held, unbroken. 0 means the wearer cannot skip, which " +
                 "leaves a wearer who cannot perform a step with no way on. Not recommended.")]
        [SerializeField, Range(0f, 5f)] private float _skipHoldSeconds = 1.5f;

        [Tooltip("The words beside the skip bar.")]
        [SerializeField] private string _skipPrompt = "Hold A or X to skip";

        [Header("Practice object")]
        [Tooltip("Metres in front of the viewer the practice object appears. Within reach.")]
        [SerializeField, Range(0.2f, 0.8f)] private float _practiceDistance = 0.45f;

        [Tooltip("Metres below eye height.")]
        [SerializeField, Range(0f, 0.8f)] private float _practiceDrop = 0.3f;

        [Tooltip("Its radius in metres.")]
        [SerializeField, Range(0.02f, 0.12f)] private float _practiceRadius = 0.045f;

        [SerializeField] private Color _practiceColor = new Color(0.98f, 0.62f, 0.12f, 1f);

        [Tooltip("The material the practice object is drawn with. ASSIGN ONE FOR A BUILD: a " +
                 "primitive's default material exists in the editor and is not shipped in a " +
                 "player, where the object would draw magenta or not at all. Create Profile " +
                 "Asset makes one from the project's render pipeline and assigns it.")]
        [SerializeField] private Material _practiceMaterial;

        [Header("Feel")]
        [Tooltip("Tick the controller when a step is completed.")]
        [SerializeField] private bool _haptics = true;

        [SerializeField, Range(0f, 1f)] private float _hapticStrength = 0.5f;

        [SerializeField, Range(0.02f, 0.5f)] private float _hapticSeconds = 0.08f;

        [Header("When it is over")]
        [Tooltip("Seconds the finished card stays up before the tutorial switches itself off. " +
                 "A host that drives the tutorial from its own flow usually takes it down sooner.")]
        [SerializeField, Range(0f, 5f)] private float _doneLingerSeconds = 1.5f;

        [Tooltip("Remember on this device that the tutorial was completed, and pass straight " +
                 "through it afterwards. OFF by default: a shared training headset meets a new " +
                 "wearer on most launches.")]
        [SerializeField] private bool _rememberCompletion;

        [Tooltip("The saved-preference key completion is remembered under.")]
        [SerializeField] private string _completionKey = "ControllerTutorialKit.Completed";

        [Header("Placement (In Front Of Viewer only)")]
        [Tooltip("Metres in front of the viewer.")]
        [SerializeField, Range(0.5f, 4f)] private float _distance = 1.4f;

        [Tooltip("Metres above (+) or below (-) eye height.")]
        [SerializeField, Range(-0.6f, 0.6f)] private float _heightOffset = -0.05f;

        public IReadOnlyList<ControllerTutorialLesson> Lessons => _lessons;
        public float PressThreshold => _pressThreshold;
        public float ReleaseThreshold => _releaseThreshold;
        public string Heading => _heading;
        public string LeftName => _leftName;
        public string RightName => _rightName;
        public string DoneTitle => _doneTitle;
        public string DoneDetail => _doneDetail;
        public bool Haptics => _haptics;
        public float HapticStrength => _hapticStrength;
        public float HapticSeconds => _hapticSeconds;
        public float DoneLingerSeconds => _doneLingerSeconds;
        public bool RememberCompletion => _rememberCompletion;
        public string CompletionKey => _completionKey;
        public float Distance => _distance;
        public bool PressToContinue => _pressToContinue;

        /// <summary>What the session is given: below zero for "by the clock".</summary>
        public float PressToContinueAfter => _pressToContinue ? Mathf.Max(0f, _pressToContinueAfter) : -1f;

        public float IntroSeconds => _introSeconds;
        public float DemoSeconds => _demoSeconds;
        public string IntroTitle => _introTitle;
        public string IntroDetail => _introDetail;
        public bool InHandCallouts => _inHandCallouts;
        public TutorialControl SkipControl => _skipControl;
        public float SkipHoldSeconds => _skipHoldSeconds;
        public string SkipPrompt => _skipPrompt;
        public float PracticeDistance => _practiceDistance;
        public float PracticeDrop => _practiceDrop;
        public float PracticeRadius => _practiceRadius;
        public Color PracticeColor => _practiceColor;
        public Material PracticeMaterial => _practiceMaterial;
        public float HeightOffset => _heightOffset;

        /// <summary>The lesson a reading is on, or null when it is on none.</summary>
        public ControllerTutorialLesson LessonFor(in TutorialReading reading)
        {
            int i = reading.LessonIndex;
            return i >= 0 && i < _lessons.Count ? _lessons[i] : null;
        }

        /// <summary>
        /// The one line that says what to do right now. Composed here rather than in a view so
        /// every view says the same thing, and so the wording is data.
        /// </summary>
        public string StatusFor(in TutorialReading reading)
        {
            switch (reading.Stage)
            {
                case TutorialStage.Idle:
                case TutorialStage.Finished:
                    return string.Empty;

                case TutorialStage.Release:
                    return _releasePrompt;

                case TutorialStage.Showing:
                    if (_pressToContinue) return _continuePrompt;
                    return reading.Kind == TutorialStepKind.Demo ? _demoPrompt : string.Empty;
            }

            if (reading.IsPractice)
                return reading.Stage == TutorialStage.Hold ? _practiceLetGoPrompt : _practicePickUpPrompt;

            // A missing controller outranks the instruction: the instruction cannot be followed.
            if (reading.LeftMissing && reading.RightMissing) return _missingBothPrompt;
            if (reading.LeftMissing) return Format(_missingPrompt, _leftName);
            if (reading.RightMissing) return Format(_missingPrompt, _rightName);

            if (reading.Stage == TutorialStage.Hold) return _holdPrompt;

            return Format(_pressPrompt, HandPhrase(reading));
        }

        /// <summary>
        /// The line that sends the wearer's eyes to the controller in their hand. Shown by a view
        /// only when the real controller is visible there; empty when there is nothing to look at.
        /// </summary>
        public string LookHintFor(in TutorialReading reading)
        {
            if (reading.Stage == TutorialStage.Idle || reading.Stage == TutorialStage.Finished)
                return string.Empty;

            // The thing to look at during practice is the object, not the hand.
            if (reading.IsPractice) return _practiceLookPrompt;

            return Format(_lookPrompt, HandPhrase(reading));
        }

        private string HandPhrase(in TutorialReading reading)
            => reading.EitherHand ? _eitherPhrase
             : reading.LeftAsked && reading.RightAsked ? _bothPhrase
             : reading.LeftAsked ? _leftPhrase
             : _rightPhrase;

        // A prompt edited to drop its {0} must still be shown, not throw.
        private static string Format(string pattern, string argument)
        {
            if (string.IsNullOrEmpty(pattern)) return string.Empty;
            return pattern.Contains("{0}") ? pattern.Replace("{0}", argument) : pattern;
        }
    }
}
