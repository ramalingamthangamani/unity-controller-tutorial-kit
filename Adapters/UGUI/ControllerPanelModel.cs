using UnityEngine;

namespace ControllerTutorialKit.Adapters.UGUI
{
    /// <summary>
    /// One real controller model standing on the instruction card: a copy of the rig's own
    /// model, held in front of its place on the card, turned between a front view and a side
    /// view, with one control coloured and named when asked.
    ///
    /// <b>IT IS A 3D OBJECT IN FRONT OF A FLAT CARD.</b> The card is a canvas and the model is
    /// geometry, so the model is not a child of the canvas (which is scaled to a fraction of a
    /// millimetre per unit). It hangs beside the card in the scene and is put back on its place
    /// every frame, a hand's width toward the viewer so that turning it never pushes it through
    /// the card.
    ///
    /// <b>IT IS SIZED BY ITS OWN BOUNDS.</b> Each controller generation is a different size and
    /// is exported about a different pivot. The copy is centred on the middle of what it draws
    /// and scaled until its longest side is the style's Model Size, so every generation fills
    /// its place on the card the same and turns about its own middle.
    ///
    /// The left hand's poses are the right hand's mirrored, so the two turn away from each other.
    /// </summary>
    internal sealed class ControllerPanelModel
    {
        private const float TurnSharpness = 5f;
        private const float SettledDegrees = 6f;

        // On the card the part itself is coloured, so the ring is only a pin for the line, and
        // the name stays close: the card is not wide.
        private const float PanelRing = 30f;
        private static readonly Vector2 PanelOffset = new Vector2(60f, 45f);

        private readonly TutorialHand _hand;
        private readonly IControllerTutorialModels _source;
        private readonly GameObject _holder;
        private readonly GameObject _model;
        private readonly ControllerPartHighlight _highlight;
        private readonly ControllerCallout _callout;

        private Transform _bone;
        private TutorialControl _boneFor;
        private bool _boneSearched;
        private bool _placed;

        private ControllerPanelModel(TutorialHand hand, IControllerTutorialModels source, GameObject model,
                                     ControllerTutorialCardStyle style, int layer, HideFlags flags,
                                     GameObject owner)
        {
            _hand = hand;
            _source = source;
            _model = model;

            _holder = new GameObject("ControllerTutorial Panel Model (" + hand + ")");
            _holder.hideFlags = flags;

            // Beside the card, not in whichever scene happens to be active: see TutorialSceneHome.
            TutorialSceneHome.Adopt(_holder, owner);

            model.transform.SetParent(_holder.transform, false);

            foreach (Transform t in _holder.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = layer;
                t.gameObject.hideFlags = flags;
            }

            // Centre on what is drawn, and size by it. The holder is still at the origin here,
            // so a world measurement IS a measurement in the holder's frame.
            Bounds bounds = BoundsOf(model);
            model.transform.position -= bounds.center;

            float longest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            _holder.transform.localScale = Vector3.one * (longest > 1e-4f ? style.ModelSize / longest : 1f);

            SkinnedMeshRenderer skinned = BodyOf(model);
            if (skinned != null) _highlight = new ControllerPartHighlight(skinned);

            _callout = new ControllerCallout("ControllerTutorial Panel Callout (" + hand + ")",
                                             hand == TutorialHand.Left ? -1f : 1f, style, layer,
                                             style.PanelCalloutScale, style.ControlHighlight, flags,
                                             PanelRing, PanelOffset, owner);
        }

        /// <summary>
        /// False once the model has been destroyed from outside (its scene was unloaded under
        /// it). The card then builds a new one rather than standing on an empty place.
        /// </summary>
        public bool IsAlive => _holder != null;

        /// <summary>A model for this hand, or null when the rig has none to copy.</summary>
        public static ControllerPanelModel Create(TutorialHand hand, IControllerTutorialModels source,
                                                  ControllerTutorialCardStyle style, int layer,
                                                  HideFlags flags, GameObject owner)
        {
            if (source == null) return null;

            GameObject model = source.Create(hand);
            return model != null
                ? new ControllerPanelModel(hand, source, model, style, layer, flags, owner)
                : null;
        }

        /// <summary>
        /// Stand on <paramref name="place"/>, in the front or the side view, with
        /// <paramref name="control"/> coloured and named when <paramref name="highlighted"/>.
        /// </summary>
        public void Draw(RectTransform place, ControllerTutorialCardStyle style, bool sideView,
                         bool highlighted, TutorialControl control, float pressed, Color color,
                         string label, Transform viewer, bool snap)
        {
            if (_holder == null || place == null) return;

            if (!_holder.activeSelf) _holder.SetActive(true);

            // The card reads from behind its forward axis, so "toward the viewer" is backward.
            Vector3 position = place.TransformPoint(place.rect.center) - place.forward * style.ModelStandOff;

            Vector3 euler = sideView ? style.SideViewEuler : style.FrontViewEuler;
            if (_hand == TutorialHand.Left) euler = new Vector3(euler.x, -euler.y, -euler.z);

            Quaternion target = place.rotation * Quaternion.Euler(euler);

            // The first frame lands; after that it turns, so the eye can follow the controller
            // from one view to the other.
            Quaternion rotation = snap || !_placed
                ? target
                : Quaternion.Slerp(_holder.transform.rotation, target,
                                   1f - Mathf.Exp(-TurnSharpness * Time.unscaledDeltaTime));

            _holder.transform.SetPositionAndRotation(position, rotation);
            _placed = true;

            _source.SetPressed(_model, control, highlighted ? Mathf.Clamp01(pressed) : 0f);

            // Turn first, then point: a name and its line swinging through a quarter turn with
            // the part are a blur, and the eye should arrive at the side view before the colour.
            bool settled = Quaternion.Angle(rotation, target) <= SettledDegrees;

            Transform bone = highlighted && settled ? BoneFor(control) : null;

            if (bone == null)
            {
                if (_highlight != null) _highlight.Hide();
                _callout.Hide();
                return;
            }

            // The name points at the middle of the coloured part when there is one, and at the
            // bone otherwise.
            Vector3 point = bone.position;
            if (_highlight != null && _highlight.Show(bone, color) && _highlight.TryGetCentre(out Vector3 centre))
                point = centre;

            _callout.Draw(point, viewer, label, color);
        }

        public void Hide()
        {
            if (_holder != null && _holder.activeSelf) _holder.SetActive(false);
            if (_callout != null) _callout.Hide();

            // Next time it is shown it lands in place rather than turning from where it was.
            _placed = false;
        }

        public void Destroy()
        {
            if (_highlight != null) _highlight.Destroy();
            if (_callout != null) _callout.Destroy();

            if (_holder == null) return;

            if (Application.isPlaying) Object.Destroy(_holder);
            else Object.DestroyImmediate(_holder);
        }

        /// <summary>
        /// The mesh that IS the controller: the one switched on with the most vertices.
        ///
        /// ⚠ Not simply the first skinned mesh. The models also carry a four-vertex battery
        /// indicator, switched off, and on the left controller it comes first in the hierarchy.
        /// Taking it left that controller with no highlight at all and nothing to say why.
        /// </summary>
        private static SkinnedMeshRenderer BodyOf(GameObject model)
        {
            SkinnedMeshRenderer best = null;
            int most = -1;

            foreach (SkinnedMeshRenderer candidate in model.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if (!candidate.enabled || candidate.sharedMesh == null) continue;

                int vertices = candidate.sharedMesh.vertexCount;
                if (vertices <= most) continue;

                most = vertices;
                best = candidate;
            }

            return best;
        }

        private Transform BoneFor(TutorialControl control)
        {
            if (!_boneSearched || control != _boneFor)
            {
                _boneSearched = true;
                _boneFor = control;
                _bone = _source.FindControl(_model, _hand, control);
            }

            return _bone;
        }

        /// <summary>
        /// The space the model occupies, measured in the HOLDER's frame while the holder stands
        /// at the origin, unturned and unscaled.
        ///
        /// ⚠ NOT in the model's own frame. These models' roots carry the file's unit scale
        /// (0.01), so a size expressed in the model's local units is a hundred times too large,
        /// and a controller sized from it comes out a speck. The holder has no such scale, and
        /// it is the holder that is moved and scaled.
        ///
        /// Only what is switched on counts: the models carry parts that are off (a battery
        /// indicator) and would stretch the box around something nobody sees.
        /// </summary>
        private static Bounds BoundsOf(GameObject model)
        {
            var bounds = new Bounds();
            bool first = true;

            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(false))
            {
                if (!renderer.enabled) continue;

                if (first) { bounds = renderer.bounds; first = false; }
                else bounds.Encapsulate(renderer.bounds);
            }

            return first ? new Bounds(Vector3.zero, Vector3.one * 0.1f) : bounds;
        }
    }
}
