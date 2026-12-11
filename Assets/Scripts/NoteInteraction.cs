using UnityEngine;

public class NoteInteraction : MonoBehaviour, IInteractable
{
    [Header("Nội dung tờ giấy")]
    public string title = "Tờ giấy";
    [TextArea(5, 15)]
    public string content = "Nhập nội dung tờ giấy ở đây...";

    [Header("Nút gợi ý (World Space)")]
    public GameObject promptObject;
    bool showPrompt;

    void Start()
    {
        SetPromptVisible(false);
    }

    public void Interact()
    {
        if (NoteUI.Instance == null) return;

        NoteUI.Instance.Show(title, content);
        SetPromptVisible(false);
    }

    public void SetPromptVisible(bool visible)
    {
        showPrompt = visible;
        if (promptObject != null && !transform.IsChildOf(promptObject.transform)) promptObject.SetActive(false);
    }

    void OnGUI()
    {
        if (!PlayerInventory.InputBlocked && showPrompt && !NoteUI.IsOpen && !A10QuestManager.ModalOpen && Time.timeScale > 0)
            HorrorUI.Hint("E", "Đọc ghi chú");
    }
    void OnDisable() { showPrompt = false; }
}
