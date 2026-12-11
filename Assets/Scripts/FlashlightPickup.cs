using UnityEngine;

public class FlashlightPickup : MonoBehaviour, IInteractable
{
    bool prompt;
    public void SetPromptVisible(bool visible) { prompt = visible; }
    public void Interact()
    {
        if (!PlayerInventory.Instance || PlayerInventory.InputBlocked) return;
        PlayerInventory.Instance.RegisterFlashlightModel(transform);
        PlayerInventory.Instance.Add("flashlight", "Đèn pin", "Đèn pin cầm tay dùng để soi đường trong tòa A10.\n\nNhấn F để bật hoặc tắt, hoặc dùng nút bên dưới.\nĐèn không cần pin dự phòng.");
        gameObject.SetActive(false);
    }
    void OnGUI()
    {
        if (prompt && !PlayerInventory.InputBlocked && !NoteUI.IsOpen && !A10QuestManager.ModalOpen && Time.timeScale > 0)
            HorrorUI.Hint("E", "Nhặt đèn pin · F để bật/tắt sau khi nhặt");
    }
    void OnDisable() { prompt = false; }
}
