using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

internal static class BadmintonLibrary
{
    private const string PrefabFolder = "Assets/Characters/Prefabs";
    private const string AnimationFolder = "Assets/Animation";

    [MenuItem("Cau long/Kiem tra thu vien")]
    private static void ValidateAssets()
    {
        var prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Select(AssetDatabase.LoadAssetAtPath<GameObject>)
            .ToArray();
        if (prefabs.Length != 6)
            Debug.LogError($"Tìm thấy {prefabs.Length}/6 prefab nhân vật.");

        foreach (var prefab in prefabs)
        {
            if (!prefab)
            {
                Debug.LogError("Có prefab không tải được.");
                continue;
            }

            var animator = prefab.GetComponent<Animator>();
            if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.avatar.isHuman)
                Debug.LogError($"{prefab.name}: không tải được Avatar Humanoid hợp lệ.", prefab);

            foreach (var skin in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!skin.sharedMesh || !skin.rootBone || skin.bones.Length != skin.sharedMesh.bindposeCount)
                    Debug.LogError($"{prefab.name}/{skin.name}: tham chiếu mesh hoặc xương thiếu.", prefab);
            }
        }

        var clips = AssetDatabase.FindAssets("t:AnimationClip", new[] { AnimationFolder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Select(AssetDatabase.LoadAssetAtPath<AnimationClip>)
            .Count(clip => clip && clip.length > 0);
        Debug.Log($"Thư viện có {prefabs.Length} prefab và {clips}/213 clip dài hơn 0 giây.");
    }

    [MenuItem("Cau long/Tao scene xem thu")]
    private static void CreatePreview()
    {
        var prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .OrderBy(path => path, StringComparer.Ordinal)
            .Select(AssetDatabase.LoadAssetAtPath<GameObject>)
            .Where(prefab => prefab)
            .ToArray();
        var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animation/Idle and Poses/Idle-Racket.anim");
        if (prefabs.Length == 0 || !idle)
        {
            Debug.LogError("Chưa mở được prefab hoặc clip Idle-Racket. Chạy Cau long > Kiem tra thu vien.");
            return;
        }

        const string previewFolder = "Assets/Preview";
        if (!AssetDatabase.IsValidFolder(previewFolder))
            AssetDatabase.CreateFolder("Assets", "Preview");
        const string controllerPath = previewFolder + "/Idle Preview.controller";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (!controller)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var machine = controller.layers[0].stateMachine;
            var state = machine.AddState(idle.name);
            state.motion = idle;
            machine.defaultState = state;
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Additive);
        for (int index = 0; index < prefabs.Length; index++)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[index], scene);
            instance.transform.position = new Vector3((index - (prefabs.Length - 1) / 2f) * 1.4f, 0, 0);
            var animator = instance.GetComponent<Animator>();
            if (animator)
                animator.runtimeAnimatorController = controller;
        }

        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.TryGetComponent<Camera>(out _))
            {
                root.transform.position = new Vector3(0, 1.45f, 10f);
                root.transform.rotation = Quaternion.Euler(4f, 180f, 0f);
            }
        }

        var path = AssetDatabase.GenerateUniqueAssetPath(previewFolder + "/Xem thu nhan vat.unity");
        EditorSceneManager.SaveScene(scene, path);
    }
}
