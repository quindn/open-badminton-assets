using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

internal sealed class BadmintonPoseEditor : EditorWindow
{
    private static readonly string[] Properties =
    {
        "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z",
        "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w",
        "m_LocalScale.x", "m_LocalScale.y", "m_LocalScale.z"
    };

    [SerializeField] private GameObject character;
    [SerializeField] private AnimationClip source;
    [SerializeField] private float poseTime;
    [SerializeField] private int sampleRate = 30;

    [MenuItem("Cau long/Luu tu the va keyframe")]
    private static void Open() => GetWindow<BadmintonPoseEditor>("Tư thế và keyframe");

    private void OnGUI()
    {
        character = (GameObject)EditorGUILayout.ObjectField("Prefab nhân vật", character, typeof(GameObject), false);
        source = (AnimationClip)EditorGUILayout.ObjectField("Clip chuyển động", source, typeof(AnimationClip), false);
        if (!character || !source || source.length <= 0)
            return;

        poseTime = EditorGUILayout.Slider("Thời điểm (giây)", poseTime, 0, source.length);
        sampleRate = EditorGUILayout.IntSlider("Mẫu mỗi giây", sampleRate, 15, 60);
        if (GUILayout.Button("Lưu một tư thế"))
            SaveClip(true);
        if (GUILayout.Button("Lưu chuyển động thành keyframe"))
            SaveClip(false);
    }

    private void SaveClip(bool poseOnly)
    {
        var suffix = poseOnly ? " - Pose" : " - Keyframes";
        var path = EditorUtility.SaveFilePanelInProject("Lưu clip", source.name + suffix, "anim", "Chọn vị trí trong Assets.");
        if (string.IsNullOrEmpty(path))
            return;
        path = AssetDatabase.GenerateUniqueAssetPath(path);
        var scene = EditorSceneManager.NewPreviewScene();
        var graph = default(PlayableGraph);
        AnimationClip result = null;
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(character, scene);
            if (!root || !root.TryGetComponent<Animator>(out var animator))
                throw new InvalidOperationException("Prefab cần có Animator ở đối tượng gốc.");
            if (source.humanMotion && (!animator.avatar || !animator.avatar.isValid || !animator.avatar.isHuman))
                throw new InvalidOperationException("Clip này cần Avatar Humanoid hợp lệ.");

            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create("Badminton Pose Sampling");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var clip = AnimationClipPlayable.Create(graph, source);
            clip.SetSpeed(0);
            var output = AnimationPlayableOutput.Create(graph, "Pose", animator);
            output.SetSourcePlayable(clip);
            graph.Play();

            var paths = new HashSet<string>();
            var targets = root.GetComponentsInChildren<Transform>(true)
                .Where(transform => transform != root.transform)
                .Select(transform => new Track(transform, AnimationUtility.CalculateTransformPath(transform, root.transform)))
                .Where(track => paths.Add(track.Path))
                .ToArray();
            int stepCount = poseOnly ? 0 : Mathf.CeilToInt(source.length * sampleRate);
            for (int step = 0; step <= stepCount; step++)
            {
                float time = poseOnly ? poseTime : Mathf.Min(source.length, (float)step / sampleRate);
                clip.SetTime(time);
                graph.Evaluate(0);
                foreach (var track in targets)
                    track.Capture(poseOnly ? 0 : time);
            }

            result = new AnimationClip { name = source.name + suffix, frameRate = sampleRate };
            var bindings = new List<EditorCurveBinding>();
            var curves = new List<AnimationCurve>();
            foreach (var track in targets)
            {
                for (int index = 0; index < Properties.Length; index++)
                {
                    bindings.Add(EditorCurveBinding.FloatCurve(track.Path, typeof(Transform), Properties[index]));
                    curves.Add(new AnimationCurve(track.Keys[index].ToArray()));
                }
            }

            AnimationUtility.SetEditorCurves(result, bindings.ToArray(), curves.ToArray());
            result.EnsureQuaternionContinuity();
            AssetDatabase.CreateAsset(result, path);
            EditorGUIUtility.PingObject(result);
            Selection.activeObject = result;
        }
        catch (Exception exception)
        {
            if (result && !AssetDatabase.Contains(result))
                DestroyImmediate(result);
            Debug.LogException(exception);
            EditorUtility.DisplayDialog("Chưa lưu được clip", exception.Message, "Đóng");
        }
        finally
        {
            if (graph.IsValid())
                graph.Destroy();
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    private sealed class Track
    {
        public string Path { get; }
        public List<Keyframe>[] Keys { get; } = Properties.Select(_ => new List<Keyframe>()).ToArray();
        private readonly Transform target;
        private Quaternion previousRotation;

        public Track(Transform target, string path)
        {
            this.target = target;
            Path = path;
        }

        public void Capture(float time)
        {
            var p = target.localPosition;
            var q = target.localRotation;
            var s = target.localScale;
            if (Keys[0].Count > 0 && Quaternion.Dot(previousRotation, q) < 0)
                q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            previousRotation = q;
            float[] values = { p.x, p.y, p.z, q.x, q.y, q.z, q.w, s.x, s.y, s.z };
            for (int index = 0; index < Keys.Length; index++)
                Keys[index].Add(new Keyframe(time, values[index]));
        }
    }
}
