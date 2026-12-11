using UnityEngine;

// The cabinet frame and its other leaf are siblings of the working door pivot.
// Relay their collider hits to that door without enabling interaction while locked.
public class CabinetInteraction : MonoBehaviour, IInteractable
{
    public DoorInteraction door;
    public bool isLocked;
    public bool CanInteract => isActiveAndEnabled && !isLocked && door && door.isActiveAndEnabled;

    void Awake()
    {
        if (!door) door = GetComponentInChildren<DoorInteraction>(true);
        SetLocked(isLocked);
    }

    public void SetLocked(bool locked)
    {
        isLocked = locked;
        if (!door) return;
        door.enabled = true;
        door.interactionLocked = locked;
        if (locked) door.SetPromptVisible(false);
    }

    public void Interact()
    {
        if (CanInteract) door.Interact();
    }

    public void SetPromptVisible(bool visible)
    {
        if (door) door.SetPromptVisible(visible && CanInteract);
    }
}
