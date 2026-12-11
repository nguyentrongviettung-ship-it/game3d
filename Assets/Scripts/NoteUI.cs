using TMPro;
using UnityEngine;

// Gắn vào Canvas (Screen Space) luôn bật. Panel con sẽ được bật/tắt.
public class NoteUI : MonoBehaviour
{
    public static NoteUI Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance._isOpen;
    bool _isOpen;
    string _title, _body;
    Vector2 _scroll;
    CursorLockMode _oldLock;
    bool _oldCursor;

    [Header("Tham chiếu UI")]
    public GameObject panel;
    public TMP_Text titleText;   // có thể để trống
    public TMP_Text bodyText;

    void Awake()
    {
        Instance = this;
        if (panel) panel.SetActive(false);
    }

    public void Show(string title, string body)
    {
        if (PlayerInventory.Instance) PlayerInventory.Instance.Add("note:" + title + ":" + body, title, body);
        if (!_isOpen)
        {
            _oldLock = Cursor.lockState;
            _oldCursor = Cursor.visible;
        }
        _title = title;
        _body = body;
        _scroll = Vector2.zero;
        _isOpen = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (titleText != null) titleText.text = title;
        if (bodyText) bodyText.text = body;
        if (panel) panel.SetActive(false);
    }

    public void Hide()
    {
        if (_isOpen)
        {
            Cursor.lockState = _oldLock;
            Cursor.visible = _oldCursor;
        }
        _isOpen = false;
        if (panel) panel.SetActive(false);
    }

    void OnGUI()
    {
        if (!_isOpen) return;
        using (HorrorUI.Begin())
        {
            var modal = HorrorUI.Modal(string.IsNullOrEmpty(_title) ? "GHI CHÚ" : _title, "MANH MỐI / TÒA A10");
            Rect area = new Rect(modal.x + 32, modal.y + 118, 496, 320);
            var bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
            float height = Mathf.Max(area.height, bodyStyle.CalcHeight(new GUIContent(_body ?? ""), 470));
            _scroll = GUI.BeginScrollView(area, _scroll, new Rect(0, 0, 470, height));
            HorrorUI.Text(new Rect(0, 0, 470, height), _body ?? "", 17);
            GUI.EndScrollView();
            if (HorrorUI.Button(new Rect(modal.x + 130, modal.y + 472, 300, 44), "ĐÓNG  ·  E / ESC")) Hide();
        }
    }

    void OnDisable() { Hide(); }
    void OnDestroy() { if (Instance == this) Instance = null; }
}
