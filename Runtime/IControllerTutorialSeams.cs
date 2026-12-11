using System;
using UnityEngine;

namespace ControllerTutorialKit
{
    /// <summary>
    /// Where controller state comes from. One implementation per XR stack, living in
    /// <c>Adapters/</c>; the runtime never names a device SDK.
    /// </summary>
    public interface IControllerTutorialInput
    {
        /// <summary>Is this hand's controller connected? Connected, not tracked: a controller
        /// resting out of the cameras' view still reports its buttons.</summary>
        bool IsConnected(TutorialHand hand);

        /// <summary>How far a control is pressed, 0 to 1. A digital button answers 0 or 1.</summary>
        float Read(TutorialHand hand, TutorialControl control);
    }

    /// <summary>
    /// The controller's motor. Optional: with none registered the tutorial is simply silent in
    /// the hand.
    /// </summary>
    public interface IControllerTutorialHaptics
    {
        /// <summary>Run this hand's motor at a strength of 0 to 1 until told otherwise. Zero
        /// stops it. The tutorial does the timing, so an implementation holds no state.</summary>
        void SetVibration(TutorialHand hand, float strength);
    }

    /// <summary>
    /// The real controllers in the wearer's hands. Optional: with none registered, or when it
    /// has no anchor to give (a desk simulator, a controller that is asleep), a view falls back
    /// to drawing the controller itself.
    /// </summary>
    public interface IControllerTutorialControllers
    {
        /// <summary>Make the controller models visible in the hands for the length of the
        /// tutorial. False when there are none to show.</summary>
        bool Show();

        /// <summary>Put back exactly what <see cref="Show"/> changed.</summary>
        void Restore();

        /// <summary>
        /// The transform of one control on the model the wearer is holding, for a label to point
        /// at. False when that model is not on screen right now.
        /// </summary>
        bool TryGetAnchor(TutorialHand hand, TutorialControl control, out Transform anchor);
    }

    /// <summary>
    /// Copies of the rig's own controller models, for a view to put on display and point at.
    /// Optional: with none registered a view draws a controller of its own.
    /// </summary>
    public interface IControllerTutorialModels
    {
        /// <summary>
        /// A new copy of the model the wearer is holding in this hand: only what is drawn,
        /// nothing that tracks or reads input. The caller owns it and destroys it. Null when
        /// the rig has no model to copy.
        /// </summary>
        GameObject Create(TutorialHand hand);

        /// <summary>The part of a copy that is this control, or null.</summary>
        Transform FindControl(GameObject model, TutorialHand hand, TutorialControl control);

        /// <summary>Move a control on a copy as if it were pressed this far, 0 to 1.</summary>
        void SetPressed(GameObject model, TutorialControl control, float value);
    }

    /// <summary>
    /// A real object for the wearer to pick up and let go. Optional: with none registered, a
    /// lesson that asks for practice ends with its presses.
    /// </summary>
    public interface IControllerTutorialPractice
    {
        /// <summary>
        /// Put the object in the room. Called once as its step begins.
        /// <paramref name="material"/> may be null; an implementation then uses whatever it
        /// can, and says so, because "whatever it can" is not guaranteed to exist in a build.
        /// </summary>
        void Spawn(Vector3 position, float radius, Color color, Material material);

        /// <summary>True while it is in a hand.</summary>
        bool IsHeld { get; }

        /// <summary>Take it away. Safe to call when there is none.</summary>
        void Despawn();
    }

    /// <summary>
    /// Whatever draws the tutorial. It is told what the state is and decides nothing.
    /// </summary>
    public interface IControllerTutorialView
    {
        /// <summary>Come on screen, laid out for this profile.</summary>
        void Show(ControllerTutorialProfile profile);

        /// <summary>
        /// Hand over the controllers in the wearer's hands, so the view can point at the real
        /// button. Null means there are none and the view draws its own.
        /// </summary>
        void BindControllers(IControllerTutorialControllers controllers);

        /// <summary>Draw one frame. <paramref name="lesson"/> is null once finished.</summary>
        void Render(in TutorialReading reading, ControllerTutorialLesson lesson, string status);

        /// <summary>Go away.</summary>
        void Hide();
    }

    /// <summary>
    /// Where adapters announce themselves, so that nothing has to be wired in a scene.
    ///
    /// An adapter registers from a <c>RuntimeInitializeOnLoadMethod</c>; a
    /// <see cref="ControllerTutorial"/> with nothing assigned asks here. A component's own
    /// <c>SetInput</c> / <c>SetView</c> / <c>SetHaptics</c> always wins over the registry.
    /// </summary>
    public static class ControllerTutorialServices
    {
        public static IControllerTutorialInput Input { get; private set; }
        public static string InputName { get; private set; }

        public static IControllerTutorialHaptics Haptics { get; private set; }

        public static IControllerTutorialControllers Controllers { get; private set; }

        public static IControllerTutorialPractice Practice { get; private set; }

        public static IControllerTutorialModels Models { get; private set; }

        /// <summary>Builds a view under a parent transform. Null when no UI adapter compiled.</summary>
        public static Func<Transform, ControllerTutorialProfile, IControllerTutorialView> ViewFactory
        {
            get;
            private set;
        }

        public static string ViewName { get; private set; }

        public static void RegisterInput(IControllerTutorialInput input, string name)
        {
            Input = input;
            InputName = name;
        }

        public static void RegisterHaptics(IControllerTutorialHaptics haptics) => Haptics = haptics;

        public static void RegisterControllers(IControllerTutorialControllers controllers)
            => Controllers = controllers;

        public static void RegisterPractice(IControllerTutorialPractice practice) => Practice = practice;

        public static void RegisterModels(IControllerTutorialModels models) => Models = models;

        public static void RegisterViewFactory(
            Func<Transform, ControllerTutorialProfile, IControllerTutorialView> factory, string name)
        {
            ViewFactory = factory;
            ViewName = name;
        }

        /// <summary>What is registered, in one line.</summary>
        public static string Describe()
            => "input: " + (Input != null ? InputName : "NONE") +
               " | haptics: " + (Haptics != null ? "yes" : "none") +
               " | in-hand controllers: " + (Controllers != null ? "yes" : "none (drawn instead)") +
               " | practice object: " + (Practice != null ? "yes" : "none (presses only)") +
               " | controller models: " + (Models != null ? "yes" : "none (drawn instead)") +
               " | view: " + (ViewFactory != null ? ViewName : "NONE");
    }
}
