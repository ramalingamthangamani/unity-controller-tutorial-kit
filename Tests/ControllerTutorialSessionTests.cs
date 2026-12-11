using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ControllerTutorialKit.Tests
{
    /// <summary>
    /// The tutorial's rules, proved with no headset: a session is fed plain numbers and asked
    /// what it made of them.
    /// </summary>
    public class ControllerTutorialSessionTests
    {
        private const float Press = 0.6f;
        private const float Release = 0.2f;
        private const float Frame = 0.1f;

        private static ControllerTutorialSession Session(params ControllerTutorialLesson[] lessons)
        {
            var session = new ControllerTutorialSession(lessons, Press, Release);
            session.Begin();
            return session;
        }

        private static ControllerTutorialLesson Lesson(TutorialControl control, TutorialHands hands,
                                                       float hold = 0f)
            => new ControllerTutorialLesson(control.ToString(), "title", "instruction", control, hands, hold);

        private static TutorialInput Both(float left, float right) => new TutorialInput(true, true, left, right);

        private static TutorialEvents Tick(ControllerTutorialSession session, float left, float right)
            => session.Tick(Both(left, right), Frame);

        // ── Shape ───────────────────────────────────────────────────────────────

        [Test]
        public void Each_in_turn_is_two_steps_and_the_rest_are_one()
        {
            Assert.AreEqual(2, Session(Lesson(TutorialControl.IndexTrigger, TutorialHands.EachInTurn)).StepCount);
            Assert.AreEqual(1, Session(Lesson(TutorialControl.IndexTrigger, TutorialHands.Either)).StepCount);
            Assert.AreEqual(1, Session(Lesson(TutorialControl.IndexTrigger, TutorialHands.Left)).StepCount);
            Assert.AreEqual(1, Session(Lesson(TutorialControl.IndexTrigger, TutorialHands.BothTogether)).StepCount);
        }

        [Test]
        public void A_tutorial_with_no_lessons_is_finished_at_once()
        {
            ControllerTutorialSession session = Session();

            Assert.IsTrue(session.IsFinished);
            Assert.AreEqual(TutorialEvents.None, Tick(session, 1f, 1f));
        }

        [Test]
        public void A_null_lesson_is_passed_over()
        {
            ControllerTutorialSession session =
                Session(null, Lesson(TutorialControl.Grip, TutorialHands.Left));

            Assert.AreEqual(1, session.StepCount);
            Assert.AreEqual(1, session.Reading.LessonIndex, "The index is the lesson's place in the list.");
        }

        [Test]
        public void Nothing_happens_before_begin()
        {
            var session = new ControllerTutorialSession(
                new[] { Lesson(TutorialControl.IndexTrigger, TutorialHands.Left) }, Press, Release);

            Assert.AreEqual(TutorialEvents.None, session.Tick(Both(1f, 1f), Frame));
            Assert.AreEqual(TutorialStage.Idle, session.Reading.Stage);
        }

        // ── A press ─────────────────────────────────────────────────────────────

        [Test]
        public void A_press_completes_the_step_and_letting_go_moves_on()
        {
            ControllerTutorialSession session =
                Session(Lesson(TutorialControl.IndexTrigger, TutorialHands.EachInTurn));

            Tick(session, 0f, 0f);
            Assert.AreEqual(TutorialEvents.StepCompleted, Tick(session, 1f, 0f));
            Assert.AreEqual(TutorialStage.Release, session.Reading.Stage);
            Assert.AreEqual(0, session.Reading.StepIndex);

            // Still down: the next step does not start under a held control.
            Assert.AreEqual(TutorialEvents.None, Tick(session, 1f, 0f));

            Assert.AreEqual(TutorialEvents.None, Tick(session, 0f, 0f));
            Assert.AreEqual(1, session.Reading.StepIndex);
            Assert.IsTrue(session.Reading.RightAsked);
            Assert.IsFalse(session.Reading.LeftAsked);
        }

        [Test]
        public void The_wrong_hand_completes_nothing()
        {
            ControllerTutorialSession session =
                Session(Lesson(TutorialControl.IndexTrigger, TutorialHands.Left));

            Tick(session, 0f, 0f);
            Assert.AreEqual(TutorialEvents.None, Tick(session, 0f, 1f));
            Assert.AreEqual(TutorialStage.Press, session.Reading.Stage);
        }

        [Test]
        public void A_control_already_down_when_the_step_starts_does_not_count()
        {
            // The wearer arrives still holding the trigger from whatever came before.
            ControllerTutorialSession session =
                Session(Lesson(TutorialControl.IndexTrigger, TutorialHands.Left));

            Assert.AreEqual(TutorialEvents.None, Tick(session, 1f, 0f));
            Assert.AreEqual(TutorialEvents.None, Tick(session, 1f, 0f));
            Assert.AreEqual(TutorialStage.Press, session.Reading.Stage);

            Tick(session, 0f, 0f);
            Assert.AreEqual(TutorialEvents.StepCompleted, Tick(session, 1f, 0f));
        }

        [Test]
        public void A_half_press_is_neither_a_press_nor_a_release()
        {
            ControllerTutorialSession session =
                Session(Lesson(TutorialControl.IndexTrigger, TutorialHands.Left));

            Tick(session, 0f, 0f);
            Assert.AreEqual(TutorialEvents.None, Tick(session, 0.4f, 0f), "Below the press threshold.");

            Tick(session, 1f, 0f);
            Assert.AreEqual(TutorialEvents.None, Tick(session, 0.4f, 0f), "Above the release threshold.");
            Assert.AreEqual(TutorialStage.Release, session.Reading.Stage);
        }

        [Test]
        public void Either_hand_will_do()
        {
            ControllerTutorialSession session =
                Session(Lesson(TutorialControl.IndexTrigger, TutorialHands.Either));

            Tick(session, 0f, 0f);
            Assert.AreEqual(TutorialEvents.StepCompleted, Tick(session, 0f, 1f));
            Assert.IsTrue(session.Reading.EitherHand);
        }

        [Test]
        public void Both_together_needs_both()
        {
            ControllerTutorialSession session =
                Session(Lesson(TutorialControl.Grip, TutorialHands.BothTogether));

            Tick(session, 0f, 0f);
            Assert.AreEqual(TutorialEvents.None, Tick(session, 1f, 0f));
            Assert.AreEqual(TutorialEvents.StepCompleted, Tick(session, 1f, 1f));
        }

        // ── A hold ──────────────────────────────────────────────────────────────

        [Test]
        public void A_hold_completes_only_after_its_time()
        {
            ControllerTutorialSession session =
                Session(Lesson(TutorialControl.Grip, TutorialHands.Left, hold: 0.25f));

            Tick(session, 0f, 0f);

            Assert.AreEqual(TutorialEvents.None, Tick(session, 1f, 0f));
            Assert.AreEqual(TutorialStage.Hold, session.Reading.Stage);
            Assert.IsTrue(session.Reading.HasHold);

            Assert.AreEqual(TutorialEvents.None, Tick(session, 1f, 0f));
            Assert.AreEqual(TutorialEvents.None, Tick(session, 1f, 0f));
            Assert.Greater(session.Reading.HoldProgress, 0.5f);

            Assert.AreEqual(TutorialEvents.StepCompleted, Tick(session, 1f, 0f));
            Assert.AreEqual(1f, session.Reading.HoldProgress, 1e-4f);
        }

        [Test]
        public void Letting_go_early_starts_the_hold_again()
        {
            ControllerTutorialSession session =
                Session(Lesson(TutorialControl.Grip, TutorialHands.Left, hold: 0.25f));

            Tick(session, 0f, 0f);
            Tick(session, 1f, 0f);
            Tick(session, 1f, 0f);
            Tick(session, 1f, 0f);

            Tick(session, 0f, 0f);
            Assert.AreEqual(TutorialStage.Press, session.Reading.Stage);
            Assert.AreEqual(0f, session.Reading.HoldProgress, 1e-4f);

            // The time already served is gone: it takes the whole hold again.
            Tick(session, 1f, 0f);
            Assert.AreEqual(TutorialEvents.None, Tick(session, 1f, 0f));
            Assert.AreEqual(TutorialEvents.None, Tick(session, 1f, 0f));
        }

        // ── Lessons and the end ─────────────────────────────────────────────────

        [Test]
        public void Moving_to_another_lesson_is_announced_and_the_last_release_finishes()
        {
            ControllerTutorialSession session = Session(
                Lesson(TutorialControl.IndexTrigger, TutorialHands.Left),
                Lesson(TutorialControl.Grip, TutorialHands.Right));

            Assert.AreEqual(TutorialControl.IndexTrigger, session.CurrentControl);

            Tick(session, 0f, 0f);
            Tick(session, 1f, 0f);
            Assert.AreEqual(TutorialEvents.LessonChanged, Tick(session, 0f, 0f));
            Assert.AreEqual(TutorialControl.Grip, session.CurrentControl);
            Assert.AreEqual(1, session.Reading.LessonIndex);

            Tick(session, 0f, 0f);
            Assert.AreEqual(TutorialEvents.StepCompleted, Tick(session, 0f, 1f));
            Assert.IsFalse(session.IsFinished, "Not until the control is let go.");

            Assert.AreEqual(TutorialEvents.Finished, Tick(session, 0f, 0f));
            Assert.IsTrue(session.IsFinished);
            Assert.AreEqual(session.StepCount, session.Reading.StepIndex);
        }

        [Test]
        public void The_two_steps_of_one_lesson_are_not_a_lesson_change()
        {
            ControllerTutorialSession session =
                Session(Lesson(TutorialControl.IndexTrigger, TutorialHands.EachInTurn));

            Tick(session, 0f, 0f);
            Tick(session, 1f, 0f);
            Assert.AreEqual(TutorialEvents.None, Tick(session, 0f, 0f));
        }

        [Test]
        public void Skip_finishes_from_anywhere()
        {
            ControllerTutorialSession session =
                Session(Lesson(TutorialControl.IndexTrigger, TutorialHands.EachInTurn));

            session.Skip();

            Assert.IsTrue(session.IsFinished);
            Assert.AreEqual(TutorialEvents.None, Tick(session, 1f, 1f));
        }

        // ── Practice on a real object ───────────────────────────────────────────

        private static ControllerTutorialLesson GrabLesson()
            => new ControllerTutorialLesson("grab", "title", "instruction", TutorialControl.Grip,
                                            TutorialHands.Left, 0f, "GRAB", TutorialPractice.GrabObject);

        private static TutorialEvents TickPractice(ControllerTutorialSession session, bool held)
            => session.Tick(new TutorialInput(true, true, 0f, 0f, held), Frame);

        [Test]
        public void Practice_is_a_step_only_when_something_can_supply_the_object()
        {
            var without = new ControllerTutorialSession(new[] { GrabLesson() }, Press, Release);
            var with = new ControllerTutorialSession(new[] { GrabLesson() }, Press, Release, true);

            Assert.AreEqual(1, without.StepCount, "No object: the lesson ends with its press.");
            Assert.AreEqual(2, with.StepCount);
        }

        [Test]
        public void Practice_completes_on_picking_up_and_then_letting_go()
        {
            var session = new ControllerTutorialSession(new[] { GrabLesson() }, Press, Release, true);
            session.Begin();

            Tick(session, 0f, 0f);
            Tick(session, 1f, 0f);
            Tick(session, 0f, 0f);

            Assert.IsTrue(session.IsPractice);
            Assert.IsTrue(session.Reading.IsPractice);
            Assert.AreEqual(TutorialStage.Press, session.Reading.Stage);

            // Pressing the button in the air is not picking the object up.
            Assert.AreEqual(TutorialEvents.None, Tick(session, 1f, 1f));
            Tick(session, 0f, 0f);

            Assert.AreEqual(TutorialEvents.None, TickPractice(session, true));
            Assert.AreEqual(TutorialStage.Hold, session.Reading.Stage);
            Assert.AreEqual(TutorialEvents.None, TickPractice(session, true), "Holding is not done.");

            TutorialEvents events = TickPractice(session, false);
            Assert.AreEqual(TutorialEvents.StepCompleted | TutorialEvents.Finished, events);
            Assert.IsTrue(session.IsFinished);
        }

        [Test]
        public void An_object_already_in_the_hand_when_practice_starts_does_not_count()
        {
            var session = new ControllerTutorialSession(new[] { GrabLesson() }, Press, Release, true);
            session.Begin();

            Tick(session, 0f, 0f);
            Tick(session, 1f, 0f);
            Tick(session, 0f, 0f);

            TickPractice(session, true);
            Assert.AreEqual(TutorialStage.Press, session.Reading.Stage);

            TickPractice(session, false);
            TickPractice(session, true);
            Assert.AreEqual(TutorialStage.Hold, session.Reading.Stage);
        }

        // ── Skipping ────────────────────────────────────────────────────────────

        [Test]
        public void Holding_the_skip_control_for_its_time_ends_the_tutorial()
        {
            var session = new ControllerTutorialSession(
                new[] { Lesson(TutorialControl.IndexTrigger, TutorialHands.EachInTurn) },
                Press, Release, false, 0.25f);
            session.Begin();

            var skipping = new TutorialInput(true, true, 0f, 0f, false, true);

            Assert.AreEqual(TutorialEvents.None, session.Tick(skipping, Frame));
            Assert.AreEqual(TutorialEvents.None, session.Tick(skipping, Frame));
            Assert.Greater(session.Reading.SkipProgress, 0.5f);

            Assert.AreEqual(TutorialEvents.Skipped, session.Tick(skipping, Frame));
            Assert.IsTrue(session.IsFinished);
        }

        [Test]
        public void Letting_go_of_the_skip_control_starts_its_time_again()
        {
            var session = new ControllerTutorialSession(
                new[] { Lesson(TutorialControl.IndexTrigger, TutorialHands.EachInTurn) },
                Press, Release, false, 0.25f);
            session.Begin();

            var skipping = new TutorialInput(true, true, 0f, 0f, false, true);

            session.Tick(skipping, Frame);
            session.Tick(skipping, Frame);
            session.Tick(Both(0f, 0f), Frame);
            Assert.AreEqual(0f, session.Reading.SkipProgress, 1e-4f);

            Assert.AreEqual(TutorialEvents.None, session.Tick(skipping, Frame));
            Assert.AreEqual(TutorialEvents.None, session.Tick(skipping, Frame));
            Assert.IsFalse(session.IsFinished);
        }

        [Test]
        public void With_no_skip_time_the_skip_control_does_nothing()
        {
            ControllerTutorialSession session =
                Session(Lesson(TutorialControl.IndexTrigger, TutorialHands.Left));

            var skipping = new TutorialInput(true, true, 0f, 0f, false, true);
            for (int i = 0; i < 50; i++) session.Tick(skipping, Frame);

            Assert.IsFalse(session.IsFinished);
        }

        // ── Showing before asking ───────────────────────────────────────────────

        private static ControllerTutorialSession Shown(float intro, float demo)
        {
            var session = new ControllerTutorialSession(
                new[]
                {
                    Lesson(TutorialControl.IndexTrigger, TutorialHands.Left),
                    Lesson(TutorialControl.Grip, TutorialHands.Right)
                },
                Press, Release, false, 0f, intro, demo);
            session.Begin();
            return session;
        }

        [Test]
        public void It_opens_on_the_controllers_then_points_out_every_control_before_asking_for_one()
        {
            ControllerTutorialSession session = Shown(0.25f, 0.25f);

            Assert.AreEqual(5, session.StepCount, "Intro, two demonstrations, two presses.");
            Assert.AreEqual(TutorialStepKind.Intro, session.Reading.Kind);
            Assert.AreEqual(TutorialStage.Showing, session.Reading.Stage);
            Assert.AreEqual(-1, session.Reading.LessonIndex);

            session.Tick(Both(0f, 0f), 0.3f);
            Assert.AreEqual(TutorialStepKind.Demo, session.Reading.Kind);
            Assert.AreEqual(TutorialControl.IndexTrigger, session.Reading.Control);
            Assert.IsTrue(session.Reading.LeftAsked && session.Reading.RightAsked,
                          "A control is pointed out on BOTH controllers, whichever hand is asked later.");

            session.Tick(Both(0f, 0f), 0.3f);
            Assert.AreEqual(TutorialStepKind.Demo, session.Reading.Kind);
            Assert.AreEqual(TutorialControl.Grip, session.Reading.Control);

            session.Tick(Both(0f, 0f), 0.3f);
            Assert.AreEqual(TutorialStepKind.Press, session.Reading.Kind);
            Assert.AreEqual(TutorialStage.Press, session.Reading.Stage);
            Assert.AreEqual(TutorialControl.IndexTrigger, session.Reading.Control);
        }

        [Test]
        public void Nothing_the_wearer_presses_hurries_or_stalls_what_is_being_shown()
        {
            ControllerTutorialSession session = Shown(0.25f, 0.25f);

            Assert.AreEqual(TutorialEvents.None, session.Tick(Both(1f, 1f), Frame));
            Assert.AreEqual(TutorialStepKind.Intro, session.Reading.Kind);
            Assert.AreEqual(0.4f, session.Reading.HoldProgress, 1e-3f);

            session.Tick(Both(1f, 1f), Frame);
            session.Tick(Both(1f, 1f), Frame);
            Assert.AreEqual(TutorialStepKind.Demo, session.Reading.Kind, "It ended by the clock.");
        }

        [Test]
        public void A_press_during_a_demonstration_is_seen_and_changes_nothing()
        {
            ControllerTutorialSession session = Shown(0.25f, 10f);
            session.Tick(Both(0f, 0f), 0.3f);
            Assert.AreEqual(TutorialStepKind.Demo, session.Reading.Kind);

            Assert.AreEqual(TutorialEvents.None, session.Tick(Both(0.8f, 0f), Frame));
            Assert.AreEqual(0.8f, session.Reading.LeftValue, 1e-4f, "The model can answer the finger.");
            Assert.AreEqual(TutorialStepKind.Demo, session.Reading.Kind, "And the step is still the clock's.");
            Assert.AreEqual(TutorialStage.Showing, session.Reading.Stage);
        }

        [Test]
        public void A_shown_step_reports_no_missing_controller()
        {
            ControllerTutorialSession session = Shown(0.25f, 0.25f);

            session.Tick(new TutorialInput(false, false, 0f, 0f), Frame);
            Assert.IsFalse(session.Reading.AnyMissing, "Nothing is asked, so nothing can be missing.");
        }

        [Test]
        public void With_no_time_given_there_is_no_introduction_and_no_demonstration()
        {
            ControllerTutorialSession session = Shown(0f, 0f);

            Assert.AreEqual(2, session.StepCount);
            Assert.AreEqual(TutorialStepKind.Press, session.Reading.Kind);
        }

        [Test]
        public void The_skip_control_works_while_something_is_being_shown()
        {
            var session = new ControllerTutorialSession(
                new[] { Lesson(TutorialControl.IndexTrigger, TutorialHands.Left) },
                Press, Release, false, 0.25f, 10f, 10f);
            session.Begin();

            var skipping = new TutorialInput(true, true, 0f, 0f, false, true);
            session.Tick(skipping, Frame);
            session.Tick(skipping, Frame);

            Assert.AreEqual(TutorialEvents.Skipped, session.Tick(skipping, Frame));
        }

        // ── Press any button to continue ────────────────────────────────────────

        private static readonly TutorialInput AnyButton = new TutorialInput(true, true, 0f, 0f, false, false, true);

        private static ControllerTutorialSession WaitsForPress(float after = 0.25f)
        {
            var session = new ControllerTutorialSession(
                new[] { Lesson(TutorialControl.IndexTrigger, TutorialHands.Left) },
                Press, Release, false, 0f, 1f, 1f, after);
            session.Begin();
            return session;
        }

        [Test]
        public void A_shown_step_that_waits_for_a_press_never_moves_on_by_itself()
        {
            ControllerTutorialSession session = WaitsForPress();

            for (int i = 0; i < 200; i++) session.Tick(Both(0f, 0f), Frame);

            Assert.AreEqual(TutorialStepKind.Intro, session.Reading.Kind);
        }

        [Test]
        public void Any_button_moves_a_shown_step_on_once_it_has_been_up_a_moment()
        {
            ControllerTutorialSession session = WaitsForPress();

            session.Tick(Both(0f, 0f), Frame);
            Assert.AreEqual(TutorialEvents.None, session.Tick(AnyButton, Frame), "Too soon: 0.2 s of 0.25.");
            Assert.AreEqual(TutorialStepKind.Intro, session.Reading.Kind);

            session.Tick(AnyButton, Frame);
            Assert.AreEqual(TutorialStepKind.Demo, session.Reading.Kind);
        }

        [Test]
        public void The_press_that_ended_one_shown_step_does_not_end_the_next()
        {
            ControllerTutorialSession session = WaitsForPress(0f);

            session.Tick(Both(0f, 0f), Frame);
            session.Tick(AnyButton, Frame);
            Assert.AreEqual(TutorialStepKind.Demo, session.Reading.Kind);

            // Still held: the demonstration stays until the button has been let go and pressed again.
            for (int i = 0; i < 20; i++) session.Tick(AnyButton, Frame);
            Assert.AreEqual(TutorialStepKind.Demo, session.Reading.Kind);

            session.Tick(Both(0f, 0f), Frame);
            session.Tick(AnyButton, Frame);
            Assert.AreEqual(TutorialStepKind.Press, session.Reading.Kind);
        }

        [Test]
        public void A_button_already_down_when_the_tutorial_opens_does_not_count()
        {
            ControllerTutorialSession session = WaitsForPress(0f);

            for (int i = 0; i < 20; i++) session.Tick(AnyButton, Frame);

            Assert.AreEqual(TutorialStepKind.Intro, session.Reading.Kind);
        }

        // ── Missing controllers ─────────────────────────────────────────────────

        [Test]
        public void A_controller_that_is_not_connected_completes_nothing_and_is_named()
        {
            ControllerTutorialSession session =
                Session(Lesson(TutorialControl.IndexTrigger, TutorialHands.Left));

            // Its axis may still hold whatever it last read.
            session.Tick(new TutorialInput(false, true, 0f, 0f), Frame);
            TutorialEvents events = session.Tick(new TutorialInput(false, true, 1f, 0f), Frame);

            Assert.AreEqual(TutorialEvents.None, events);
            Assert.IsTrue(session.Reading.LeftMissing);
            Assert.IsFalse(session.Reading.RightMissing);
            Assert.AreEqual(0f, session.Reading.LeftValue);
        }

        [Test]
        public void Either_hand_is_missing_only_when_both_are()
        {
            ControllerTutorialSession session =
                Session(Lesson(TutorialControl.IndexTrigger, TutorialHands.Either));

            session.Tick(new TutorialInput(false, true, 0f, 0f), Frame);
            Assert.IsFalse(session.Reading.AnyMissing);

            session.Tick(new TutorialInput(false, false, 0f, 0f), Frame);
            Assert.IsTrue(session.Reading.LeftMissing && session.Reading.RightMissing);
        }

        // ── Thresholds ──────────────────────────────────────────────────────────

        [Test]
        public void A_release_threshold_above_the_press_threshold_is_pulled_below_it()
        {
            // Otherwise a control could be "pressed" and "released" on the same frame.
            var session = new ControllerTutorialSession(
                new[] { Lesson(TutorialControl.IndexTrigger, TutorialHands.Left) }, 0.5f, 0.9f);
            session.Begin();

            session.Tick(Both(0f, 0f), Frame);
            Assert.AreEqual(TutorialEvents.StepCompleted, session.Tick(Both(0.6f, 0f), Frame));
            Assert.AreEqual(TutorialEvents.None, session.Tick(Both(0.6f, 0f), Frame));
            Assert.AreEqual(TutorialStage.Release, session.Reading.Stage);
        }

        // ── The words ───────────────────────────────────────────────────────────

        [Test]
        public void The_default_profile_teaches_the_trigger_then_the_grab_button()
        {
            var profile = ScriptableObject.CreateInstance<ControllerTutorialProfile>();

            try
            {
                IReadOnlyList<ControllerTutorialLesson> lessons = profile.Lessons;

                Assert.AreEqual(2, lessons.Count);
                Assert.AreEqual(TutorialControl.IndexTrigger, lessons[0].Control);
                Assert.AreEqual(TutorialControl.Grip, lessons[1].Control);
                Assert.Greater(lessons[1].HoldSeconds, 0f, "Grabbing is a hold, not a click.");
                Assert.AreEqual(TutorialPractice.GrabObject, lessons[1].Practice,
                                "Grabbing is practised on a real object.");
                Assert.Greater(profile.SkipHoldSeconds, 0f, "The wearer can always leave.");
                StringAssert.Contains("left hand", profile.LookHintFor(
                    new TutorialReading(TutorialStage.Press, 0, 0, 4, TutorialControl.IndexTrigger,
                                        true, false, false, 0f, 0f, 0f, false, false, false)));
                Assert.Less(profile.ReleaseThreshold, profile.PressThreshold);
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void The_status_line_follows_the_stage_and_names_a_missing_controller()
        {
            var profile = ScriptableObject.CreateInstance<ControllerTutorialProfile>();

            try
            {
                var session = new ControllerTutorialSession(profile.Lessons, profile.PressThreshold,
                                                            profile.ReleaseThreshold);
                Assert.IsEmpty(profile.StatusFor(session.Reading), "Idle says nothing.");

                session.Begin();
                session.Tick(Both(0f, 0f), Frame);
                StringAssert.Contains("left hand", profile.StatusFor(session.Reading));

                session.Tick(new TutorialInput(false, true, 0f, 0f), Frame);
                StringAssert.Contains(profile.LeftName, profile.StatusFor(session.Reading));

                session.Tick(Both(0f, 0f), Frame);
                session.Tick(Both(1f, 0f), Frame);
                string release = profile.StatusFor(session.Reading);
                Assert.AreEqual(TutorialStage.Release, session.Reading.Stage);
                StringAssert.Contains("let go", release);

                session.Skip();
                Assert.IsEmpty(profile.StatusFor(session.Reading), "Finished says nothing.");
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }
    }
}
