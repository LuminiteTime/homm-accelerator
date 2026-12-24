using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HommAccelerator;

/// The on-screen status: always in the main menu, for a few seconds elsewhere. A click or F8 switches the accelerator.
public sealed class StatusPanel : MonoBehaviour
{
    private const string IntroScene = "startMenu", MainMenuScene = "mainMenu";
    private const float NoticeSeconds = 3, DesignHeight = 982, Height = 34, Padding = 16, DotSize = 10;

    private static readonly Color background = new(0.05f, 0.07f, 0.12f, 0.88f), text = new(0.93f, 0.88f, 0.76f),
        on = new(0.35f, 0.85f, 0.45f), off = new(0.55f, 0.57f, 0.62f), failed = new(0.95f, 0.55f, 0.25f);

    private float noticeUntil;
    private bool inMainMenu;
    private GUIStyle label;

    public StatusPanel(IntPtr pointer) : base(pointer) { }

    private void Update() => inMainMenu = IsLoaded(MainMenuScene) || IsLoaded(IntroScene);

    private static bool IsLoaded(string scene) => SceneManager.GetSceneByName(scene).isLoaded;

    private void Toggle()
    {
        Status.Toggle();
        noticeUntil = Time.unscaledTime + NoticeSeconds;
    }

    private void OnGUI()
    {
        var input = Event.current;
        if (input.type == EventType.KeyDown && input.keyCode == KeyCode.F8) Toggle();
        if (!inMainMenu && Time.unscaledTime > noticeUntil) return;
        var scale = Screen.height / DesignHeight;
        label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
        label.fontSize = Mathf.RoundToInt(15 * scale);
        label.normal.textColor = text;

        var content = new GUIContent(Status.Problem == Problem.None ? $"{Status.Text}  ·  F8" : Status.Text);
        float height = Height * scale, padding = Padding * scale, dot = DotSize * scale;
        var textWidth = label.CalcSize(content).x;
        var width = padding + dot + padding / 2 + textWidth + padding;
        var top = inMainMenu ? Screen.height * 0.93f : Screen.height * 0.1f;
        var panel = new Rect((Screen.width - width) / 2, top, width, height);

        Fill(panel, background, height / 2);
        Fill(new Rect(panel.x + padding, panel.y + (height - dot) / 2, dot, dot), DotColor, dot / 2);
        GUI.Label(new Rect(panel.x + padding + dot + padding / 2, panel.y, textWidth + padding, height), content, label);
        if (GUI.Button(panel, GUIContent.none, GUIStyle.none)) Toggle();
    }

    private static Color DotColor => Status.Problem != Problem.None ? failed : Status.IsOn ? on : off;

    private static void Fill(Rect area, Color color, float radius) =>
        GUI.DrawTexture(area, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);

    private void OnApplicationQuit() => CrashGuard.Passed();
}
