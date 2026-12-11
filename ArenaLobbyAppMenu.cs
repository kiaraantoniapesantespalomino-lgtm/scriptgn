using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ArenaLobbyAppMenu
{
    [MenuItem("Tools/NEXUS/Crear Lobby")]
    private static void CreateLobby()
    {
        var existing = Object.FindObjectOfType<ArenaLobbyApp>();
        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            EditorGUIUtility.PingObject(existing.gameObject);
            return;
        }

        var root = new GameObject("ArenaLobbyApp");
        Undo.RegisterCreatedObjectUndo(root, "Crear Lobby NEXUS");
        Undo.AddComponent<ArenaLobbyApp>(root);
        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(root.scene);
    }

    [MenuItem("Tools/NEXUS/Crear Lobby", true)]
    private static bool CanCreateLobby()
    {
        return !EditorApplication.isPlaying;
    }
}
