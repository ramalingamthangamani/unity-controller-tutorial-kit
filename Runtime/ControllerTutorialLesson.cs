using System;
using UnityEngine;

namespace ControllerTutorialKit
{
    /// <summary>
    /// One thing the tutorial teaches: a control, which hand or hands must press it, and how
    /// long it must be held.
    ///
    /// A lesson is data. Adding a lesson for another button is a new entry in the profile's
    /// list; no code changes.
    /// </summary>
    [Serializable]
    public class ControllerTutorialLesson
    {
        [Tooltip("A stable name for this lesson, used in logs and events. Not shown to the wearer.")]
        public string Id = "lesson";

        [Tooltip("The lesson's heading on the card.")]
        public string Title = "The trigger";

        [Tooltip("What to do, and what the control is for. Name the FINGER: a wearer who sees " +
                 "hands rather than controllers cannot look for a button, only feel for one.")]
        [TextArea(2, 4)]
        public string Instruction = "Press the trigger with your index finger.";

        [Tooltip("The control this lesson teaches.")]
        public TutorialControl Control = TutorialControl.IndexTrigger;

        [Tooltip("Which hand or hands must press it. Each In Turn makes two steps, left then right.")]
        public TutorialHands Hands = TutorialHands.EachInTurn;

        [Tooltip("Seconds the control must stay pressed. 0 is a simple press. The time is " +
                 "unbroken: letting go early starts it again.")]
        [Range(0f, 5f)]
        public float HoldSeconds;

        [Tooltip("The short label that points at the real button on the controller in the " +
                 "wearer's hand. Left empty, the title is used.")]
        public string CalloutLabel = string.Empty;

        [Tooltip("Something to DO with the control once it can be pressed. Grab Object adds one " +
                 "last step: pick a real object up, then let it go. It is added only when " +
                 "something can supply the object; otherwise the lesson ends with the presses.")]
        public TutorialPractice Practice = TutorialPractice.None;

        public ControllerTutorialLesson() { }

        public ControllerTutorialLesson(string id, string title, string instruction,
                                        TutorialControl control, TutorialHands hands,
                                        float holdSeconds, string calloutLabel = "",
                                        TutorialPractice practice = TutorialPractice.None)
        {
            Id = id;
            Title = title;
            Instruction = instruction;
            Control = control;
            Hands = hands;
            HoldSeconds = holdSeconds;
            CalloutLabel = calloutLabel;
            Practice = practice;
        }

        /// <summary>The words that point at the button: the callout label, or the title.</summary>
        public string Callout => string.IsNullOrEmpty(CalloutLabel) ? Title : CalloutLabel;
    }
}
