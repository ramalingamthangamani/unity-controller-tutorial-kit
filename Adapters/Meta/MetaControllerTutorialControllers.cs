using System.Collections.Generic;
using UnityEngine;

namespace ControllerTutorialKit.Adapters.Meta
{
    /// <summary>
    /// The real controllers in the wearer's hands, on a Meta XR rig: makes the SDK's own
    /// controller models visible for the length of the tutorial, and finds the button a label
    /// should point at.
    ///
    /// <b>NOTHING IS ADDED TO THE RIG.</b> The models are the ones the rig already carries
    /// (<c>OVRControllerHelper</c> picks the right one for the headset: Quest 2, Pro, 3). They
    /// are found when the tutorial begins, so a rig built or copied later needs no wiring.
    ///
    /// <b>WHY THEY NEED SHOWING AT ALL.</b> A rig that draws hands driven by the controllers
    /// tells the helper to hide the model: its default show state hides it, and a second switch
    /// hides it whenever those hands use the natural pose. Both are recorded, opened, and put
    /// back exactly as found by <see cref="Restore"/>.
    ///
    /// ⚠ This opens the SDK's OWN two switches and nothing else. A project that hides its
    /// controllers by a means of its own (switching the visual's object off, say) has to lift
    /// that itself for the tutorial; this adapter cannot know about it. When it has not been
    /// lifted, the model is simply not on screen, <see cref="TryGetAnchor"/> answers false, and
    /// the tutorial falls back to its drawn controller. Nothing breaks.
    ///
    /// <b>THE BUTTON IS FOUND BY THE END OF ITS NAME.</b> Every generation's model names its
    /// trigger bone <c>…b_trigger_front</c> and its grab bone <c>…b_trigger_grip</c>, but only
    /// some prefix them with the side. Only a bone that is ACTIVE counts: the helper keeps every
    /// generation's model as a child and switches one on.
    /// </summary>
    public sealed class MetaControllerTutorialControllers : IControllerTutorialControllers
    {
        private struct Opened
        {
            public OVRControllerHelper Helper;
            public OVRInput.InputDeviceShowState ShowState;
            public bool ShowWithNaturalHands;
        }

        private readonly List<Opened> _opened = new List<Opened>();
        private readonly Transform[] _anchors = new Transform[2 * TutorialControls.Count];
        private readonly float[] _searchAgainAt = new float[2 * TutorialControls.Count];

        // A model that is not on screen is asked for every frame; it is looked for twice a second.
        private const float SearchInterval = 0.5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register()
            => ControllerTutorialServices.RegisterControllers(new MetaControllerTutorialControllers());

        public bool Show()
        {
            // A second Show without a Restore must not record the opened state as the original.
            if (_opened.Count > 0) Restore();

            OVRControllerHelper[] helpers = Object.FindObjectsByType<OVRControllerHelper>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);

            foreach (OVRControllerHelper helper in helpers)
            {
                if (helper == null) continue;

                _opened.Add(new Opened
                {
                    Helper = helper,
                    ShowState = helper.m_showState,
                    ShowWithNaturalHands = helper.showWhenHandsArePoweredByNaturalControllerPoses
                });

                helper.m_showState = OVRInput.InputDeviceShowState.Always;
                helper.showWhenHandsArePoweredByNaturalControllerPoses = true;
            }

            if (_opened.Count == 0)
                Debug.Log("[ControllerTutorial] No controller models on this rig (no " +
                          "OVRControllerHelper), so the tutorial draws the controller on its " +
                          "card instead.");

            return _opened.Count > 0;
        }

        public void Restore()
        {
            foreach (Opened opened in _opened)
            {
                if (opened.Helper == null) continue;

                opened.Helper.m_showState = opened.ShowState;
                opened.Helper.showWhenHandsArePoweredByNaturalControllerPoses = opened.ShowWithNaturalHands;
            }

            _opened.Clear();
            System.Array.Clear(_anchors, 0, _anchors.Length);
            System.Array.Clear(_searchAgainAt, 0, _searchAgainAt.Length);
        }

        public bool TryGetAnchor(TutorialHand hand, TutorialControl control, out Transform anchor)
        {
            int slot = (int)hand * TutorialControls.Count + (int)control;

            // A cached bone stays good only while its model is the one on screen.
            anchor = _anchors[slot];
            if (anchor != null && anchor.gameObject.activeInHierarchy) return true;

            if (Time.unscaledTime < _searchAgainAt[slot])
            {
                anchor = null;
                return false;
            }

            anchor = Find(hand, control);
            _anchors[slot] = anchor;
            _searchAgainAt[slot] = anchor != null ? 0f : Time.unscaledTime + SearchInterval;
            return anchor != null;
        }

        private Transform Find(TutorialHand hand, TutorialControl control)
        {
            string suffix = SuffixOf(hand, control);
            if (suffix == null) return null;

            foreach (Opened opened in _opened)
            {
                OVRControllerHelper helper = opened.Helper;
                if (helper == null || !helper.gameObject.activeInHierarchy) continue;
                if (!IsFor(helper, hand)) continue;

                // Active only: the other generations' models sit beside it, switched off.
                foreach (Transform bone in helper.GetComponentsInChildren<Transform>(false))
                    if (bone.name.EndsWith(suffix, System.StringComparison.Ordinal)) return bone;
            }

            return null;
        }

        private static bool IsFor(OVRControllerHelper helper, TutorialHand hand)
        {
            if (helper.m_controller == OVRInput.Controller.LTouch) return hand == TutorialHand.Left;
            if (helper.m_controller == OVRInput.Controller.RTouch) return hand == TutorialHand.Right;

            // Not told which hand it is for: read it off where it hangs in the rig.
            for (Transform t = helper.transform; t != null; t = t.parent)
            {
                if (t.name.IndexOf("Left", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return hand == TutorialHand.Left;
                if (t.name.IndexOf("Right", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return hand == TutorialHand.Right;
            }

            return false;
        }

        private static string SuffixOf(TutorialHand hand, TutorialControl control)
        {
            switch (control)
            {
                case TutorialControl.IndexTrigger: return "b_trigger_front";
                case TutorialControl.Grip: return "b_trigger_grip";
                case TutorialControl.Thumbstick: return "b_thumbstick";
                case TutorialControl.PrimaryButton: return hand == TutorialHand.Left ? "b_button_x" : "b_button_a";
                case TutorialControl.SecondaryButton: return hand == TutorialHand.Left ? "b_button_y" : "b_button_b";
                default: return null;
            }
        }
    }
}
