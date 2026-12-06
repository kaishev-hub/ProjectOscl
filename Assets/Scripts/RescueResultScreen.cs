using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class RescueResultScreen : MonoBehaviour
{
    [SerializeField] private bool showSuccess;

    private bool restarting;

    private void Start()
    {
        Debug.Log(FormattableString.Invariant(
            $"Stage 6 screen {gameObject.scene.name} shown. Clock {Time.realtimeSinceStartupAsDouble:F3} s."), this);
    }

    private void Update()
    {
        if (Keyboard.current?.rKey.wasPressedThisFrame == true)
            Restart();
    }

    private void Restart()
    {
        if (restarting)
            return;

        restarting = true;
        SceneManager.LoadSceneAsync(RescueMission.MissionScene, LoadSceneMode.Single);
    }

    private void OnGUI()
    {
        string expectedScene = showSuccess ? RescueMission.CompletedScene : RescueMission.FailedScene;
        bool hasResult = RescueMission.ResultScene == expectedScene;
        float width = Mathf.Min(520f, Screen.width - 24f);
        const float height = 220f;
        GUILayout.BeginArea(new Rect((Screen.width - width) * 0.5f,
            (Screen.height - height) * 0.5f, width, height), GUI.skin.box);
        var title = new GUIStyle(GUI.skin.label)
        {
            fontSize = 30,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        var body = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true
        };

        GUILayout.Space(10f);
        GUILayout.Label(showSuccess ? "Mission completed" : "Game over", title);
        GUILayout.Space(8f);
        string fallback = showSuccess ? "Deliver all crates to complete the mission." : "The rescue rope failed.";
        GUILayout.Label(hasResult ? RescueMission.ResultMessage : fallback, body);
        if (hasResult)
        {
            string timeLabel = showSuccess ? "Elapsed time" : "Time at failure";
            GUILayout.Label(FormattableString.Invariant(
                $"{timeLabel}  {RescueMission.ResultSeconds:F3} s"), body);
        }
        GUILayout.FlexibleSpace();
        if (restarting)
            GUILayout.Label("Restarting…", body);
        else if (GUILayout.Button("Restart rescue (R)", GUILayout.Height(32f)))
            Restart();
        GUILayout.Space(10f);
        GUILayout.EndArea();
    }
}
