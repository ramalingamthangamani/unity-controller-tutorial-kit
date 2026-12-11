using UnityEngine;

namespace ControllerTutorialKit.Adapters.Meta
{
    /// <summary>
    /// Copies of the controller models the camera rig itself uses, for the tutorial to put on
    /// display.
    ///
    /// <b>THE MODEL IS THE RIG'S OWN.</b> Every Meta rig carries an <c>OVRControllerHelper</c> per
    /// hand, and each holds one model for every controller generation. This picks the one for
    /// the headset that is on, by the same rule the helper uses, and copies it. Nothing is
    /// loaded by path and nothing is added to the rig.
    ///
    /// <b>⚠ IT DOES NOT ASK THE HELPER WHICH MODEL IS ACTIVE.</b> A project that hides its
    /// controllers often does it by switching the helper's object off, and a helper that never
    /// woke never chose a model: every generation sits there, none marked. So the choice is made
    /// here from the headset type, and the copy is switched on by hand.
    ///
    /// With no headset at all (the editor at a desk) there is nothing to go by; the Touch Plus
    /// model is used, as the current generation.
    ///
    /// The copy is the model and its animator only. It is not parented, tracked or lit by
    /// anything here; the caller places it and destroys it. The animator is kept because it is
    /// what moves the trigger and the grab button, which <see cref="SetPressed"/> drives.
    /// </summary>
    public sealed class MetaControllerTutorialModels : IControllerTutorialModels
    {
        private static readonly int Trigger = Animator.StringToHash("Trigger");
        private static readonly int Grip = Animator.StringToHash("Grip");
        private static readonly int ButtonOne = Animator.StringToHash("Button 1");
        private static readonly int ButtonTwo = Animator.StringToHash("Button 2");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register()
            => ControllerTutorialServices.RegisterModels(new MetaControllerTutorialModels());

#if UNITY_EDITOR
        // Registered in edit mode too, so the card can be previewed with the real models
        // without entering Play.
        [UnityEditor.InitializeOnLoadMethod]
        private static void RegisterInEditor() => Register();
#endif

        public GameObject Create(TutorialHand hand)
        {
            OVRControllerHelper helper = HelperFor(hand);
            if (helper == null) return null;

            GameObject source = ModelOf(helper, hand);
            if (source == null) return null;

            GameObject copy = Object.Instantiate(source);
            copy.name = "ControllerTutorial Model (" + hand + ")";
            copy.transform.SetParent(null, false);
            copy.transform.localPosition = Vector3.zero;
            copy.transform.localRotation = Quaternion.identity;
            copy.SetActive(true);

            // On display, not in the room: it should not darken the floor under the card.
            foreach (Renderer renderer in copy.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            // Animated whether or not a camera is looking, so a press never lands on a stale pose.
            var animator = copy.GetComponentInChildren<Animator>(true);
            if (animator != null) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            return copy;
        }

        public Transform FindControl(GameObject model, TutorialHand hand, TutorialControl control)
        {
            if (model == null) return null;

            string suffix = SuffixOf(hand, control);
            if (suffix == null) return null;

            foreach (Transform bone in model.GetComponentsInChildren<Transform>(true))
                if (bone.name.EndsWith(suffix, System.StringComparison.Ordinal)) return bone;

            return null;
        }

        public void SetPressed(GameObject model, TutorialControl control, float value)
        {
            if (model == null) return;

            var animator = model.GetComponentInChildren<Animator>(true);
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
                return;

            switch (control)
            {
                case TutorialControl.IndexTrigger: animator.SetFloat(Trigger, value); break;
                case TutorialControl.Grip: animator.SetFloat(Grip, value); break;
                case TutorialControl.PrimaryButton: animator.SetFloat(ButtonOne, value); break;
                case TutorialControl.SecondaryButton: animator.SetFloat(ButtonTwo, value); break;
            }
        }

        private static OVRControllerHelper HelperFor(TutorialHand hand)
        {
            OVRInput.Controller wanted = hand == TutorialHand.Left
                ? OVRInput.Controller.LTouch
                : OVRInput.Controller.RTouch;

            OVRControllerHelper[] helpers = Object.FindObjectsByType<OVRControllerHelper>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);

            foreach (OVRControllerHelper helper in helpers)
                if (helper != null && helper.m_controller == wanted) return helper;

            return null;
        }

        /// <summary>The model for the headset that is on. Mirrors the helper's own choice.</summary>
        private static GameObject ModelOf(OVRControllerHelper helper, TutorialHand hand)
        {
            bool left = hand == TutorialHand.Left;

            GameObject plus = left ? helper.m_modelMetaTouchPlusLeftController : helper.m_modelMetaTouchPlusRightController;
            GameObject pro = left ? helper.m_modelMetaTouchProLeftController : helper.m_modelMetaTouchProRightController;
            GameObject quest2 = left ? helper.m_modelOculusTouchQuest2LeftController : helper.m_modelOculusTouchQuest2RightController;
            GameObject quest1 = left ? helper.m_modelOculusTouchQuestAndRiftSLeftController : helper.m_modelOculusTouchQuestAndRiftSRightController;

            OVRPlugin.InteractionProfile profile = OVRPlugin.GetCurrentInteractionProfile(
                left ? OVRPlugin.Hand.HandLeft : OVRPlugin.Hand.HandRight);
            bool touchPro = profile == OVRPlugin.InteractionProfile.TouchPro;

            GameObject chosen;

            switch (OVRPlugin.GetSystemHeadsetType())
            {
                case OVRPlugin.SystemHeadset.Oculus_Quest_2:
                case OVRPlugin.SystemHeadset.Oculus_Link_Quest_2:
                    chosen = touchPro ? pro : quest2;
                    break;

                case OVRPlugin.SystemHeadset.Meta_Quest_Pro:
                case OVRPlugin.SystemHeadset.Meta_Link_Quest_Pro:
                    chosen = pro;
                    break;

                case OVRPlugin.SystemHeadset.Oculus_Quest:
                case OVRPlugin.SystemHeadset.Oculus_Link_Quest:
                case OVRPlugin.SystemHeadset.Rift_S:
                    chosen = quest1;
                    break;

                // Quest 3 and 3S, and no headset at all.
                default:
                    chosen = touchPro ? pro : plus;
                    break;
            }

            // A rig stripped of a generation still gets a controller rather than nothing.
            return chosen != null ? chosen
                 : plus != null ? plus
                 : quest2 != null ? quest2
                 : pro != null ? pro
                 : quest1;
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
