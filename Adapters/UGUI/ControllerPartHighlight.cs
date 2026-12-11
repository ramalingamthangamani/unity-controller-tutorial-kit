using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ControllerTutorialKit.Adapters.UGUI
{
    /// <summary>
    /// Colours ONE PART of a controller model: the trigger, say, and nothing else.
    ///
    /// A controller model is a single skinned mesh with a single material, so there is no
    /// "trigger material" to tint. What the model does have is a bone per moving part, and every
    /// vertex says which bone it follows. This builds a second mesh out of only the triangles
    /// that follow the wanted bone, skins it to the SAME bones, and draws it over the original
    /// in a flat colour. Because it shares the skeleton it moves with the part when the part is
    /// pressed.
    ///
    /// <b>IT DRAWS OVER THE MODEL, NOT THROUGH DEPTH.</b> The overlay sits exactly on the
    /// original surface, where a depth test would flicker; and a trigger seen from the far side
    /// of the controller would be hidden just when it is being pointed out. So it is drawn with
    /// the depth test off, in the UI's own shader, which every build that has any UI already
    /// carries.
    ///
    /// <b>⚠ IT NEEDS A READABLE MESH.</b> Picking triangles means reading them, and a mesh
    /// imported without Read/Write cannot be read in a player build. <see cref="Show"/> then
    /// answers false and the caller points at the part some other way. Nothing throws.
    /// </summary>
    internal sealed class ControllerPartHighlight
    {
        private static readonly int DepthTest = Shader.PropertyToID("unity_GUIZTestMode");

        private readonly SkinnedMeshRenderer _source;
        private readonly GameObject _object;
        private readonly SkinnedMeshRenderer _renderer;
        private readonly Material _material;

        private Mesh _mesh;
        private Transform _builtFor;
        private bool _hasGeometry;

        // The middle of the coloured part, kept in the frame of the bone it follows so that it
        // moves with the part and is untouched by the scale these models' roots carry.
        private Transform _centreBone;
        private Vector3 _centreLocal;

        public ControllerPartHighlight(SkinnedMeshRenderer source)
        {
            _source = source;

            _object = new GameObject("Highlight");
            _object.layer = source.gameObject.layer;
            _object.hideFlags = source.gameObject.hideFlags;

            // Beside the original and laid over it exactly.
            Transform t = _object.transform;
            t.SetParent(source.transform.parent, false);
            t.localPosition = source.transform.localPosition;
            t.localRotation = source.transform.localRotation;
            t.localScale = source.transform.localScale;

            _material = new Material(Graphic.defaultGraphicMaterial)
            {
                name = "ControllerTutorialKit (part highlight)",
                hideFlags = HideFlags.HideAndDontSave
            };
            _material.SetInt(DepthTest, (int)UnityEngine.Rendering.CompareFunction.Always);

            _renderer = _object.AddComponent<SkinnedMeshRenderer>();
            _renderer.bones = source.bones;
            _renderer.rootBone = source.rootBone;
            _renderer.localBounds = source.localBounds;
            _renderer.updateWhenOffscreen = source.updateWhenOffscreen;
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;

            _object.SetActive(false);
        }

        /// <summary>
        /// Colour the part that follows <paramref name="bone"/>. False when there is nothing to
        /// colour: the mesh cannot be read, or no triangle follows that bone.
        /// </summary>
        public bool Show(Transform bone, Color color)
        {
            if (bone != _builtFor) Build(bone);

            if (!_hasGeometry)
            {
                Hide();
                return false;
            }

            _material.color = color;
            if (!_object.activeSelf) _object.SetActive(true);
            return true;
        }

        /// <summary>
        /// The middle of the part that is coloured, in the room. A bone's own position is its
        /// hinge, which on a grab button is a finger's width from the button's face; a line that
        /// names the part should end on the part.
        /// </summary>
        public bool TryGetCentre(out Vector3 centre)
        {
            centre = default;
            if (!_hasGeometry || _centreBone == null) return false;

            centre = _centreBone.TransformPoint(_centreLocal);
            return true;
        }

        public void Hide()
        {
            if (_object != null && _object.activeSelf) _object.SetActive(false);
        }

        public void Destroy()
        {
            Kill(_mesh);
            Kill(_material);
            Kill(_object);
        }

        private void Build(Transform bone)
        {
            _builtFor = bone;
            _hasGeometry = false;
            _centreBone = null;

            Kill(_mesh);
            _mesh = null;

            Mesh source = _source != null ? _source.sharedMesh : null;
            if (bone == null || source == null || !source.isReadable) return;

            // The part is the bone and anything that hangs off it.
            Transform[] bones = _source.bones;
            var part = new HashSet<int>();
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null && (bones[i] == bone || bones[i].IsChildOf(bone))) part.Add(i);

            if (part.Count == 0) return;

            BoneWeight[] weights = source.boneWeights;
            if (weights == null || weights.Length == 0) return;

            var kept = new List<int>();

            for (int sub = 0; sub < source.subMeshCount; sub++)
            {
                int[] triangles = source.GetTriangles(sub);

                for (int i = 0; i + 2 < triangles.Length; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];

                    // boneIndex0 is the strongest influence. All three corners must follow the
                    // part, or the overlay would spill onto the body where they meet.
                    if (part.Contains(weights[a].boneIndex0) &&
                        part.Contains(weights[b].boneIndex0) &&
                        part.Contains(weights[c].boneIndex0))
                    {
                        kept.Add(a);
                        kept.Add(b);
                        kept.Add(c);
                    }
                }
            }

            if (kept.Count == 0) return;

            // Where the middle of the part is, as its own bone sees it. A bind pose takes a
            // vertex from the mesh into its bone's frame, so no scale has to be reasoned about.
            int anchor = -1;
            for (int i = 0; i < bones.Length && anchor < 0; i++)
                if (bones[i] == bone) anchor = i;
            if (anchor < 0)
                foreach (int index in part) { anchor = index; break; }

            Matrix4x4[] bind = source.bindposes;
            Vector3[] vertices = source.vertices;

            if (anchor >= 0 && anchor < bind.Length)
            {
                Vector3 sum = Vector3.zero;
                foreach (int vertex in kept) sum += bind[anchor].MultiplyPoint3x4(vertices[vertex]);

                _centreBone = bones[anchor];
                _centreLocal = sum / kept.Count;
            }

            // A full copy keeps the vertices, weights and bind poses; only the triangles change.
            _mesh = Object.Instantiate(source);
            _mesh.name = "ControllerTutorialKit (part)";
            _mesh.hideFlags = HideFlags.HideAndDontSave;
            _mesh.subMeshCount = 1;
            _mesh.SetTriangles(kept, 0);

            _renderer.sharedMesh = _mesh;
            _hasGeometry = true;
        }

        private static void Kill(Object target)
        {
            if (target == null) return;

            if (Application.isPlaying) Object.Destroy(target);
            else Object.DestroyImmediate(target);
        }
    }
}
