using UnityEngine;

namespace ControllerTutorialKit.Adapters.Meta
{
    /// <summary>
    /// The tutorial's eyes and motor on a Meta XR project: Touch controllers through
    /// <c>OVRInput</c>.
    ///
    /// It registers itself when the assemblies load, so a project on Meta's SDK wires nothing.
    /// It holds no state: the tutorial asks, this answers.
    ///
    /// It asks what is CONNECTED, not what is tracked. A controller resting at the wearer's
    /// side is out of the cameras' view and untracked while still reporting its buttons.
    ///
    /// Anything that feeds <c>OVRInput</c> feeds this, which includes a desk simulator that
    /// writes onto <c>OVRInput</c>'s own controller entries.
    /// </summary>
    public sealed class MetaControllerTutorialInput : IControllerTutorialInput, IControllerTutorialHaptics
    {
        public const string AdapterName = "Meta XR (OVRInput)";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register()
        {
            var adapter = new MetaControllerTutorialInput();
            ControllerTutorialServices.RegisterInput(adapter, AdapterName);
            ControllerTutorialServices.RegisterHaptics(adapter);
        }

        public bool IsConnected(TutorialHand hand) => OVRInput.IsControllerConnected(ControllerOf(hand));

        public float Read(TutorialHand hand, TutorialControl control)
        {
            OVRInput.Controller controller = ControllerOf(hand);

            switch (control)
            {
                case TutorialControl.IndexTrigger:
                    return OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, controller);

                case TutorialControl.Grip:
                    return OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, controller);

                // Asked of one controller, Button.One is A on the right and X on the left.
                case TutorialControl.PrimaryButton:
                    return OVRInput.Get(OVRInput.Button.One, controller) ? 1f : 0f;

                case TutorialControl.SecondaryButton:
                    return OVRInput.Get(OVRInput.Button.Two, controller) ? 1f : 0f;

                case TutorialControl.Thumbstick:
                    return OVRInput.Get(OVRInput.Button.PrimaryThumbstick, controller) ? 1f : 0f;

                default:
                    return 0f;
            }
        }

        public void SetVibration(TutorialHand hand, float strength)
        {
            float amplitude = Mathf.Clamp01(strength);
            OVRInput.SetControllerVibration(amplitude > 0f ? 1f : 0f, amplitude, ControllerOf(hand));
        }

        private static OVRInput.Controller ControllerOf(TutorialHand hand)
            => hand == TutorialHand.Left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
    }
}
