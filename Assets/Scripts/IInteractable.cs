// Mọi vật có thể tương tác bằng phím E (cửa, tờ giấy, ...) đều implement interface này
public interface IInteractable
{
    void Interact();
    void SetPromptVisible(bool visible);
}