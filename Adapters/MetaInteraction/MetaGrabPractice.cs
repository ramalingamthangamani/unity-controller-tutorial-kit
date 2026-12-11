using Oculus.Interaction;
using Oculus.Interaction.Grab;
using Oculus.Interaction.HandGrab;
using UnityEngine;

namespace ControllerTutorialKit.Adapters.MetaInteraction
{
    /// <summary>
    /// The thing the wearer picks up to practise the grab button, on a Meta Interaction SDK rig:
    /// a ball that hangs in the air in front of them, can be taken with either hand, and stays
    /// where it is let go.
    ///
    /// It is built in code when its step begins and destroyed when the step ends. No prefab, and
    /// nothing in any scene.
    ///
    /// <b>⚠ IT CARRIES BOTH KINDS OF GRAB.</b> A controller grab and a hand grab are different
    /// interactor types with different registries, and a rig that draws hands driven by the
    /// controllers reaches for things with the HAND one. An object wired for only one of them is
    /// out of reach of the other and nothing says so; it looks like the hand missed.
    ///
    /// <b>⚠ IT IS ASSEMBLED SWITCHED OFF.</b> The SDK's components check their references in
    /// <c>Start</c> and disable themselves for good if one is missing, so everything is added
    /// and wired on an inactive object and only then switched on.
    ///
    /// <b>⚠ IT TAKES A PALM GRAB ONLY.</b> A hand grab accepts a pinch as well by default, and
    /// on controller-driven hands a pinch is the TRIGGER. The lesson is the grab button, so a
    /// ball the trigger could pick up would let the wearer pass it with the wrong finger.
    ///
    /// <b>⚠ ITS MATERIAL IS HANDED TO IT.</b> A primitive comes with a default material in the
    /// editor that is not shipped in a player build, where it draws magenta or not at all. The
    /// profile carries a real material asset; with none given this says so, once.
    ///
    /// It does not fall: kinematic, no gravity. A ball that dropped to the floor on release would
    /// be a second lesson (bend down and find it) inside the first.
    /// </summary>
    public sealed class MetaGrabPractice : IControllerTutorialPractice
    {
        private GameObject _ball;
        private Grabbable _grabbable;
        private MaterialPropertyBlock _block;
        private bool _warnedNoMaterial;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColor = Shader.PropertyToID("_Color");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register()
            => ControllerTutorialServices.RegisterPractice(new MetaGrabPractice());

        public bool IsHeld => _grabbable != null && _grabbable.SelectingPointsCount > 0;

        public void Spawn(Vector3 position, float radius, Color color, Material material)
        {
            Despawn();

            // A primitive brings a mesh and a collider. Its material is replaced below.
            _ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _ball.name = "ControllerTutorial Practice Ball";
            _ball.SetActive(false);

            _ball.transform.SetPositionAndRotation(position, Quaternion.identity);
            _ball.transform.localScale = Vector3.one * (radius * 2f);

            var body = _ball.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.isKinematic = true;

            _grabbable = _ball.AddComponent<Grabbable>();
            _grabbable.InjectOptionalRigidbody(body);

            var controllerGrab = _ball.AddComponent<GrabInteractable>();
            controllerGrab.InjectRigidbody(body);
            controllerGrab.InjectOptionalPointableElement(_grabbable);

            var handGrab = _ball.AddComponent<HandGrabInteractable>();
            handGrab.InjectRigidbody(body);
            handGrab.InjectOptionalPointableElement(_grabbable);
            handGrab.InjectSupportedGrabTypes(GrabTypeFlags.Palm);

            var renderer = _ball.GetComponent<Renderer>();
            if (renderer != null)
            {
                if (material != null)
                {
                    renderer.sharedMaterial = material;
                }
                else if (!_warnedNoMaterial)
                {
                    _warnedNoMaterial = true;
                    Debug.LogWarning("[ControllerTutorial] The practice ball was given no " +
                                     "material (the profile's Practice Material is empty), so " +
                                     "it uses the primitive's default. That draws in the editor " +
                                     "and is NOT shipped in a player build. Assign a material " +
                                     "on the tutorial profile.");
                }

                if (_block == null) _block = new MaterialPropertyBlock();
                _block.SetColor(BaseColor, color);
                _block.SetColor(LegacyColor, color);
                renderer.SetPropertyBlock(_block);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            _ball.SetActive(true);
        }

        public void Despawn()
        {
            if (_ball != null) Object.Destroy(_ball);

            _ball = null;
            _grabbable = null;
        }
    }
}
