using System.Collections.Generic;
using UnityEngine;

namespace ControllerTutorialKit
{
    /// <summary>
    /// The tutorial's rules, with no scene, no device and no clock of its own: a list of steps
    /// walked one at a time, each one Press, then (if the lesson asks) Hold, then Release.
    ///
    /// It is a plain class so every rule can be proved in a test without a headset.
    ///
    /// <b>A STEP ARMS ONLY AFTER ITS CONTROL HAS BEEN SEEN RELEASED.</b> A tutorial often begins
    /// the moment after something else used the same control (a "hold both triggers to start"
    /// screen, say), so the wearer arrives with it still down. Without this the first step
    /// would complete on its first frame and teach nothing.
    ///
    /// <b>A HOLD IS UNBROKEN.</b> Letting go early returns the step to Press and the time to
    /// zero. A bar that only sagged would invite pumping the control.
    ///
    /// <b>EVERY STEP ENDS WITH LETTING GO.</b> The next step does not start until the control is
    /// released, which is also what teaches that letting go of the grab button drops things.
    ///
    /// A controller that is not connected reads as zero and can complete nothing. The reading
    /// says which one is missing, so a view can ask for it rather than sit silent.
    ///
    /// <b>A PRACTICE STEP IS JUDGED ON THE OBJECT, NOT THE BUTTON.</b> "Pick it up, then let it
    /// go" completes on the edge from held to not held, whichever hand and however it was
    /// grabbed. It exists only when the caller says an object can be supplied; a lesson that
    /// asks for practice with nothing to practise on simply ends with its presses.
    ///
    /// <b>IT CAN SHOW BEFORE IT ASKS.</b> Given a time for them, the session opens with an
    /// introduction (the controllers, nothing asked) and then one demonstration per lesson (the
    /// control pointed out on both hands, nothing asked), and only after ALL of those does the
    /// first press begin. These steps are ended either by the clock, or (given a
    /// press-to-continue time) by the wearer pressing ANY control, in their own time. A press
    /// counts only after every control has been seen released, so the press that ended one
    /// step cannot end the next, and only after the step has been up for a moment, so a button
    /// already on its way down does not flick past a card nobody has read.
    ///
    /// <b>THE WEARER CAN ALWAYS LEAVE.</b> Holding the skip control for its full, unbroken time
    /// ends the tutorial from any step.
    /// </summary>
    public sealed class ControllerTutorialSession
    {
        private struct Step
        {
            public int Lesson;
            public TutorialControl Control;
            public bool Left;
            public bool Right;
            public bool Either;
            public float Hold;
            public bool Practice;

            /// <summary>Above zero for a step that only shows: how long it stays up.</summary>
            public float Show;
            public TutorialStepKind Kind;
        }

        private readonly List<Step> _steps = new List<Step>();
        private readonly float _press;
        private readonly float _release;

        private TutorialStage _stage = TutorialStage.Idle;
        private int _index = -1;
        private bool _armed;
        private float _held;
        private float _skipHeld;
        private readonly float _skipSeconds;

        // Below zero: shown steps end by the clock. Zero or more: they wait for any press, and
        // this is the least time one stays up before a press is accepted.
        private readonly float _continueAfter;

        /// <param name="lessons">The lessons, in order. Null entries are passed over.</param>
        /// <param name="pressThreshold">How far (0 to 1) a control must be pressed to count.</param>
        /// <param name="releaseThreshold">How far it must come back up to count as let go.
        /// Kept below the press threshold, so a finger resting at the edge cannot flutter.</param>
        /// <param name="practiceAvailable">True when something can supply a practice object.
        /// False drops every practice step.</param>
        /// <param name="skipHoldSeconds">Seconds the skip control must be held. 0 or less
        /// means the wearer cannot skip.</param>
        /// <param name="introSeconds">Seconds the opening is shown. 0 or less leaves it out.</param>
        /// <param name="demoSeconds">Seconds each control is pointed out before anything is
        /// asked. 0 or less leaves the demonstrations out.</param>
        public ControllerTutorialSession(IReadOnlyList<ControllerTutorialLesson> lessons,
                                         float pressThreshold, float releaseThreshold,
                                         bool practiceAvailable = false, float skipHoldSeconds = 0f,
                                         float introSeconds = 0f, float demoSeconds = 0f,
                                         float pressToContinueAfter = -1f)
        {
            _continueAfter = pressToContinueAfter;
            _press = Mathf.Clamp(pressThreshold, 0.05f, 1f);
            _release = Mathf.Clamp(releaseThreshold, 0f, _press - 0.01f);
            _skipSeconds = Mathf.Max(0f, skipHoldSeconds);

            // Everything that is only shown comes first, in order: the opening, then each control.
            if (lessons != null && lessons.Count > 0)
            {
                if (introSeconds > 0f) AddShown(-1, default, TutorialStepKind.Intro, introSeconds);

                if (demoSeconds > 0f)
                {
                    for (int i = 0; i < lessons.Count; i++)
                        if (lessons[i] != null)
                            AddShown(i, lessons[i].Control, TutorialStepKind.Demo, demoSeconds);
                }
            }

            if (lessons != null)
            {
                for (int i = 0; i < lessons.Count; i++)
                {
                    ControllerTutorialLesson lesson = lessons[i];
                    if (lesson == null) continue;

                    float hold = Mathf.Max(0f, lesson.HoldSeconds);

                    switch (lesson.Hands)
                    {
                        case TutorialHands.Left:
                            Add(i, lesson.Control, true, false, false, hold);
                            break;
                        case TutorialHands.Right:
                            Add(i, lesson.Control, false, true, false, hold);
                            break;
                        case TutorialHands.EachInTurn:
                            Add(i, lesson.Control, true, false, false, hold);
                            Add(i, lesson.Control, false, true, false, hold);
                            break;
                        case TutorialHands.BothTogether:
                            Add(i, lesson.Control, true, true, false, hold);
                            break;
                        default:
                            Add(i, lesson.Control, true, true, true, hold);
                            break;
                    }

                    if (practiceAvailable && lesson.Practice == TutorialPractice.GrabObject)
                        AddPractice(i, lesson.Control);
                }
            }

            Publish(default);
        }

        /// <summary>How many steps the whole tutorial has.</summary>
        public int StepCount => _steps.Count;

        public bool IsRunning => _stage != TutorialStage.Idle && _stage != TutorialStage.Finished;

        public bool IsFinished => _stage == TutorialStage.Finished;

        /// <summary>The control the current step is about. Read this to know what to sample
        /// before calling <see cref="Tick"/>.</summary>
        public TutorialControl CurrentControl
            => _index >= 0 && _index < _steps.Count ? _steps[_index].Control : default;

        /// <summary>The state as of the last tick.</summary>
        public TutorialReading Reading { get; private set; }

        /// <summary>True while the current step is a practice on a real object.</summary>
        public bool IsPractice
            => IsRunning && _index >= 0 && _index < _steps.Count && _steps[_index].Practice;

        /// <summary>Start at the first step. A tutorial with no steps is finished at once.</summary>
        public void Begin()
        {
            _held = 0f;
            _skipHeld = 0f;
            _armed = false;

            if (_steps.Count == 0)
            {
                _index = 0;
                _stage = TutorialStage.Finished;
            }
            else
            {
                _index = 0;
                _stage = _steps[0].Show > 0f ? TutorialStage.Showing : TutorialStage.Press;
            }

            Publish(default);
        }

        /// <summary>End now, whatever step it is on.</summary>
        public void Skip()
        {
            _index = _steps.Count;
            _stage = TutorialStage.Finished;
            Publish(default);
        }

        /// <summary>
        /// Advance by one frame. <paramref name="input"/> is the reading of
        /// <see cref="CurrentControl"/> on both hands.
        /// </summary>
        public TutorialEvents Tick(in TutorialInput input, float deltaTime)
        {
            if (!IsRunning) return TutorialEvents.None;

            // The way out comes first, and it is unbroken like every other hold here.
            if (_skipSeconds > 0f)
            {
                _skipHeld = input.SkipHeld ? _skipHeld + Mathf.Max(0f, deltaTime) : 0f;

                if (_skipHeld >= _skipSeconds)
                {
                    Skip();
                    return TutorialEvents.Skipped;
                }
            }

            Step step = _steps[_index];

            if (step.Show > 0f)
            {
                TutorialEvents shown = TutorialEvents.None;

                _held += Mathf.Max(0f, deltaTime);

                if (_continueAfter < 0f)
                {
                    if (_held >= step.Show) Advance(step.Lesson, ref shown);
                }
                else if (!_armed)
                {
                    if (!input.AnyPressed) _armed = true;
                }
                else if (input.AnyPressed && _held >= _continueAfter)
                {
                    Advance(step.Lesson, ref shown);
                }

                Publish(input);
                return shown;
            }

            if (step.Practice) return TickPractice(step, input);

            float left = input.LeftConnected ? Mathf.Clamp01(input.Left) : 0f;
            float right = input.RightConnected ? Mathf.Clamp01(input.Right) : 0f;

            bool leftDown = left >= _press;
            bool rightDown = right >= _press;

            bool pressed = step.Either
                ? leftDown || rightDown
                : (!step.Left || leftDown) && (!step.Right || rightDown);

            bool clear = (!step.Left || left <= _release) && (!step.Right || right <= _release);

            TutorialEvents events = TutorialEvents.None;

            switch (_stage)
            {
                case TutorialStage.Press:
                    if (!_armed)
                    {
                        if (clear) _armed = true;
                    }
                    else if (pressed)
                    {
                        if (step.Hold <= 0f)
                        {
                            Complete(step, ref events);
                        }
                        else
                        {
                            _stage = TutorialStage.Hold;
                            _held = 0f;
                        }
                    }

                    break;

                case TutorialStage.Hold:
                    if (pressed)
                    {
                        _held += Mathf.Max(0f, deltaTime);
                        if (_held >= step.Hold) Complete(step, ref events);
                    }
                    else
                    {
                        _held = 0f;
                        _stage = TutorialStage.Press;
                    }

                    break;

                case TutorialStage.Release:
                    if (clear) Advance(step.Lesson, ref events);
                    break;
            }

            Publish(input);
            return events;
        }

        // Press = waiting to be picked up; Hold = in the hand; letting go completes the step and
        // moves straight on, because the letting go IS the release.
        private TutorialEvents TickPractice(Step step, in TutorialInput input)
        {
            TutorialEvents events = TutorialEvents.None;

            if (_stage == TutorialStage.Press)
            {
                // Armed on "not held", for the same reason a press arms on "released".
                if (!_armed)
                {
                    if (!input.PracticeHeld) _armed = true;
                }
                else if (input.PracticeHeld)
                {
                    _stage = TutorialStage.Hold;
                }
            }
            else if (_stage == TutorialStage.Hold && !input.PracticeHeld)
            {
                events |= TutorialEvents.StepCompleted;
                Advance(step.Lesson, ref events);
            }

            Publish(input);
            return events;
        }

        private void AddShown(int lesson, TutorialControl control, TutorialStepKind kind, float seconds)
        {
            _steps.Add(new Step
            {
                Lesson = lesson,
                Control = control,
                Left = kind == TutorialStepKind.Demo,
                Right = kind == TutorialStepKind.Demo,
                Either = true,
                Show = seconds,
                Kind = kind
            });
        }

        private void AddPractice(int lesson, TutorialControl control)
        {
            _steps.Add(new Step
            {
                Lesson = lesson,
                Control = control,
                Left = true,
                Right = true,
                Either = true,
                Hold = 0f,
                Practice = true
            });
        }

        private void Add(int lesson, TutorialControl control, bool left, bool right, bool either,
                         float hold)
        {
            _steps.Add(new Step
            {
                Lesson = lesson,
                Control = control,
                Left = left,
                Right = right,
                Either = either,
                Hold = hold
            });
        }

        private void Complete(Step step, ref TutorialEvents events)
        {
            _held = step.Hold;
            _stage = TutorialStage.Release;
            events |= TutorialEvents.StepCompleted;
        }

        private void Advance(int fromLesson, ref TutorialEvents events)
        {
            _index++;
            _held = 0f;

            // The next step may be on the other hand, which has not been seen released.
            _armed = false;

            if (_index >= _steps.Count)
            {
                _stage = TutorialStage.Finished;
                events |= TutorialEvents.Finished;
                return;
            }

            _stage = _steps[_index].Show > 0f ? TutorialStage.Showing : TutorialStage.Press;
            if (_steps[_index].Lesson != fromLesson) events |= TutorialEvents.LessonChanged;
        }

        private void Publish(in TutorialInput input)
        {
            if (_stage == TutorialStage.Idle || _stage == TutorialStage.Finished)
            {
                int at = _stage == TutorialStage.Finished ? _steps.Count : 0;
                Reading = new TutorialReading(_stage, -1, at, _steps.Count, default, false, false,
                                              false, 0f, 0f, 0f, false, false, false);
                return;
            }

            Step step = _steps[_index];
            float skip = _skipSeconds > 0f ? Mathf.Clamp01(_skipHeld / _skipSeconds) : 0f;

            // Only shown: nothing is asked, so nothing is judged and nothing can be missing.
            // A demonstration still PASSES ON how far its control is pressed. Its card names the
            // control, and a wearer who tries it there should see it answer; the clock, not the
            // press, is what ends the step.
            if (step.Show > 0f)
            {
                bool live = step.Kind == TutorialStepKind.Demo;
                float shownLeft = live && input.LeftConnected ? Mathf.Clamp01(input.Left) : 0f;
                float shownRight = live && input.RightConnected ? Mathf.Clamp01(input.Right) : 0f;

                Reading = new TutorialReading(_stage, step.Lesson, _index, _steps.Count, step.Control,
                                              step.Left, step.Right, true, shownLeft, shownRight,
                                              _continueAfter < 0f ? Mathf.Clamp01(_held / step.Show) : 0f,
                                              false, false, false, false, skip, step.Kind);
                return;
            }

            float left = input.LeftConnected ? Mathf.Clamp01(input.Left) : 0f;
            float right = input.RightConnected ? Mathf.Clamp01(input.Right) : 0f;

            // Either hand will do, so one absent controller stops nothing; only both absent does.
            bool leftMissing = step.Either
                ? !input.LeftConnected && !input.RightConnected
                : step.Left && !input.LeftConnected;

            bool rightMissing = step.Either
                ? !input.LeftConnected && !input.RightConnected
                : step.Right && !input.RightConnected;

            bool hasHold = step.Hold > 0f;
            float progress = hasHold
                ? Mathf.Clamp01(_held / step.Hold)
                : _stage == TutorialStage.Release ? 1f : 0f;

            Reading = new TutorialReading(_stage, step.Lesson, _index, _steps.Count, step.Control,
                                          step.Left, step.Right, step.Either, left, right,
                                          progress, hasHold, leftMissing, rightMissing,
                                          step.Practice, skip);
        }
    }
}
