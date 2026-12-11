using System;

namespace ControllerTutorialKit
{
    /// <summary>A control on a hand controller that a lesson can teach.</summary>
    public enum TutorialControl
    {
        /// <summary>The trigger under the index finger.</summary>
        IndexTrigger = 0,

        /// <summary>The grab (grip) button under the middle finger.</summary>
        Grip = 1,

        /// <summary>The lower face button: A on the right controller, X on the left.</summary>
        PrimaryButton = 2,

        /// <summary>The upper face button: B on the right controller, Y on the left.</summary>
        SecondaryButton = 3,

        /// <summary>The thumbstick, pressed in.</summary>
        Thumbstick = 4
    }

    /// <summary>How many values <see cref="TutorialControl"/> has. Arrays indexed by a control
    /// are this long.</summary>
    public static class TutorialControls
    {
        public const int Count = 5;
    }

    /// <summary>One of the wearer's two hands.</summary>
    public enum TutorialHand
    {
        Left = 0,
        Right = 1
    }

    /// <summary>Which hand, or hands, a lesson asks for.</summary>
    public enum TutorialHands
    {
        /// <summary>Whichever hand presses first. One step.</summary>
        Either = 0,

        /// <summary>The left hand only. One step.</summary>
        Left = 1,

        /// <summary>The right hand only. One step.</summary>
        Right = 2,

        /// <summary>The left hand, then the right. Two steps.</summary>
        EachInTurn = 3,

        /// <summary>Both hands at the same moment. One step.</summary>
        BothTogether = 4
    }

    /// <summary>Something a lesson has the wearer DO with the control once they can press it.</summary>
    public enum TutorialPractice
    {
        /// <summary>Nothing more: pressing the control is the whole lesson.</summary>
        None = 0,

        /// <summary>Pick a real object up with the control, then let it go. One extra step,
        /// added only when something can supply the object.</summary>
        GrabObject = 1
    }

    /// <summary>What kind of step the tutorial is on.</summary>
    public enum TutorialStepKind
    {
        /// <summary>The wearer presses (and perhaps holds) a control.</summary>
        Press = 0,

        /// <summary>The wearer picks a real object up and lets it go.</summary>
        Practice = 1,

        /// <summary>The opening: the controllers are shown, nothing is asked. Timed.</summary>
        Intro = 2,

        /// <summary>One control is pointed out and named on both controllers, nothing is
        /// asked. Timed.</summary>
        Demo = 3
    }

    /// <summary>Where the current step stands.</summary>
    public enum TutorialStage
    {
        /// <summary>Not begun.</summary>
        Idle = 0,

        /// <summary>Waiting for the control to be pressed.</summary>
        Press = 1,

        /// <summary>Pressed, and being timed against the lesson's hold.</summary>
        Hold = 2,

        /// <summary>Done, and waiting for the control to be let go before the next step.</summary>
        Release = 3,

        /// <summary>Every step is done.</summary>
        Finished = 4,

        /// <summary>Something is being shown and the wearer only watches. It ends by itself.</summary>
        Showing = 5
    }

    /// <summary>What one tick of the session changed. More than one can be set.</summary>
    [Flags]
    public enum TutorialEvents
    {
        None = 0,

        /// <summary>The current step's press (and hold) was completed on this tick.</summary>
        StepCompleted = 1,

        /// <summary>The session moved on to a step that belongs to a different lesson.</summary>
        LessonChanged = 2,

        /// <summary>The last step was let go; the tutorial is over.</summary>
        Finished = 4,

        /// <summary>The wearer held the skip control for its full time; the tutorial is over.</summary>
        Skipped = 8
    }

    /// <summary>Why a tutorial ended.</summary>
    public enum TutorialOutcome
    {
        /// <summary>The wearer performed every step.</summary>
        Finished = 0,

        /// <summary>Something called <c>Skip()</c>.</summary>
        Skipped = 1,

        /// <summary>No input source was registered, so no step could ever be performed.</summary>
        NoInput = 2,

        /// <summary>The profile remembers completion, and this device has completed it before.</summary>
        AlreadyCompleted = 3
    }

    /// <summary>Where the tutorial stands in the room when it begins.</summary>
    public enum TutorialPlacement
    {
        /// <summary>Moved in front of the viewer, at eye height, facing them.</summary>
        InFrontOfViewer = 0,

        /// <summary>Left exactly where the scene has it.</summary>
        AsAuthored = 1
    }

    /// <summary>
    /// One frame of what the controllers report for the control being taught. Values are 0 to 1;
    /// a digital button is 0 or 1.
    /// </summary>
    public readonly struct TutorialInput
    {
        public readonly bool LeftConnected;
        public readonly bool RightConnected;
        public readonly float Left;
        public readonly float Right;

        /// <summary>The practice object is in a hand right now.</summary>
        public readonly bool PracticeHeld;

        /// <summary>The skip control is down on either hand.</summary>
        public readonly bool SkipHeld;

        /// <summary>Any control at all is down on either hand.</summary>
        public readonly bool AnyPressed;

        public TutorialInput(bool leftConnected, bool rightConnected, float left, float right,
                             bool practiceHeld = false, bool skipHeld = false,
                             bool anyPressed = false)
        {
            AnyPressed = anyPressed;
            LeftConnected = leftConnected;
            RightConnected = rightConnected;
            Left = left;
            Right = right;
            PracticeHeld = practiceHeld;
            SkipHeld = skipHeld;
        }
    }

    /// <summary>
    /// Everything a view needs to draw the tutorial, published once per tick by
    /// <see cref="ControllerTutorialSession"/>. A view reads this and nothing else.
    /// </summary>
    public readonly struct TutorialReading
    {
        public readonly TutorialStage Stage;

        /// <summary>Index into the profile's lesson list, or -1 when idle or finished.</summary>
        public readonly int LessonIndex;

        /// <summary>The current step across the whole tutorial, 0-based. Equals
        /// <see cref="StepCount"/> once finished.</summary>
        public readonly int StepIndex;

        public readonly int StepCount;

        public readonly TutorialControl Control;

        /// <summary>True when this step is asked of the left hand.</summary>
        public readonly bool LeftAsked;

        /// <summary>True when this step is asked of the right hand.</summary>
        public readonly bool RightAsked;

        /// <summary>True when either hand alone satisfies the step. Both asked flags are set.</summary>
        public readonly bool EitherHand;

        /// <summary>How far the control is pressed on each hand, 0 to 1. Zero when that
        /// controller is not connected.</summary>
        public readonly float LeftValue;

        public readonly float RightValue;

        /// <summary>Progress through the lesson's hold, 0 to 1. Stays at 1 through Release.</summary>
        public readonly float HoldProgress;

        /// <summary>True when this step has a hold to time at all.</summary>
        public readonly bool HasHold;

        /// <summary>The step needs the left controller and it is not connected.</summary>
        public readonly bool LeftMissing;

        /// <summary>The step needs the right controller and it is not connected.</summary>
        public readonly bool RightMissing;

        /// <summary>This step is a practice on a real object, not a bare press. During it,
        /// <see cref="TutorialStage.Press"/> means "not picked up yet" and
        /// <see cref="TutorialStage.Hold"/> means "in the hand".</summary>
        public readonly bool IsPractice;

        /// <summary>Progress through the skip hold, 0 to 1.</summary>
        public readonly float SkipProgress;

        /// <summary>What kind of step this is.</summary>
        public readonly TutorialStepKind Kind;

        /// <summary>True while the wearer is only being shown something.</summary>
        public bool IsShowing => Stage == TutorialStage.Showing;

        public TutorialReading(TutorialStage stage, int lessonIndex, int stepIndex, int stepCount,
                               TutorialControl control, bool leftAsked, bool rightAsked,
                               bool eitherHand, float leftValue, float rightValue,
                               float holdProgress, bool hasHold, bool leftMissing,
                               bool rightMissing, bool isPractice = false, float skipProgress = 0f,
                               TutorialStepKind kind = TutorialStepKind.Press)
        {
            IsPractice = isPractice;
            SkipProgress = skipProgress;
            Kind = isPractice ? TutorialStepKind.Practice : kind;
            Stage = stage;
            LessonIndex = lessonIndex;
            StepIndex = stepIndex;
            StepCount = stepCount;
            Control = control;
            LeftAsked = leftAsked;
            RightAsked = rightAsked;
            EitherHand = eitherHand;
            LeftValue = leftValue;
            RightValue = rightValue;
            HoldProgress = holdProgress;
            HasHold = hasHold;
            LeftMissing = leftMissing;
            RightMissing = rightMissing;
        }

        public bool IsFinished => Stage == TutorialStage.Finished;

        /// <summary>True when the step cannot be performed until a controller is picked up.</summary>
        public bool AnyMissing => LeftMissing || RightMissing;
    }
}
