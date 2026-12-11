using UnityEngine;

public class A10QuestInteractable : MonoBehaviour, IInteractable
{
    public enum Kind { Note, Key, Lock, Fuse, Switch, Keypad, Card, Exit }
    public Kind kind;
    public A10QuestManager manager;
    bool showPrompt;
    public void SetPromptVisible(bool visible) { showPrompt = visible; }
    public void Interact()
    {
        if (kind == Kind.Switch)
        {
            if (manager) manager.ActivatePowerSwitch(GetComponent<PowerSwitchAnimation>());
            return;
        }
        if (manager && manager.Interact(kind)) gameObject.SetActive(false);
    }
    void OnDisable() { showPrompt = false; }
    void OnGUI()
    {
        if (!PlayerInventory.InputBlocked && showPrompt && !A10QuestManager.ModalOpen && !NoteUI.IsOpen && Time.timeScale > 0)
        {
            string[] labels = { "Đọc ghi chú", "Nhặt chìa khóa", "Mở ổ khóa tủ", "Nhặt cầu chì",
                "Lắp cầu chì và bật điện", "Nhập mật mã", "Nhặt thẻ xe", "Rời khỏi tòa A10" };
            HorrorUI.Hint("E", labels[(int)kind]);
        }
    }
}
