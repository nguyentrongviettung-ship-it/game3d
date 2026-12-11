using System.Collections;
using UnityEngine;

public class A10QuestManager : MonoBehaviour
{
    public enum Stage { ReadNote, FindKey, UnlockCabinet, FindFuse, RestorePower, EnterCode, CollectCard, Escape, Complete, Failed }
    public Stage stage;
    public string doorCode = "1745";
    public float remainingSeconds = 900;
    public HorrorAtmosphere atmosphere;
    public static bool ModalOpen { get; private set; }
    public const string OpeningNote = "Muốn lấy lại thứ đã mất, hãy tìm đúng con đường.\n\nChìa khóa trên bàn giáo viên trong phòng có tủ sắt. Tủ giữ cầu chì.\n\nCông tắc đỏ ở gần cửa phòng ấy. Bàn phím nằm cạnh cửa phòng cuối hành lang.\n\nTiết học kết thúc lúc 17 giờ 45. Bốn chữ số ấy mở lối đến chiếc thẻ.\n\nCó thẻ rồi, hãy quay về cầu thang có biển EXIT trước 18 giờ.";
    public bool InputBlocked => noteOpen || keypadOpen;
    public GameObject fuseObject, cardObject;
    public DoorInteraction cabinetDoor, finalDoor;
    public CabinetInteraction questCabinet;
    public string message;
    float messageUntil;
    bool noteOpen, keypadOpen;
    CabinetInteraction cabinetInteraction;
    Coroutine powerSequence;
    PowerSwitchAnimation activeSwitch;
    bool powerSwitchBusy;
    bool guardCheckOpen;
    float beforeGuardTimeScale;
    PlayerMovement checkedPlayer;
    A10GuardPatrol checkingGuard;
    string enteredCode = "";
    CursorLockMode oldLock;
    bool oldCursor;
    readonly string[] objectives = {
        "Đọc ghi chú trên bàn", "Tìm chìa khóa", "Dùng chìa khóa mở ổ khóa tủ",
        "Mở tủ sắt và lấy cầu chì", "Lắp cầu chì và bật công tắc đỏ",
        "Nhập mã tại bàn phím để mở phòng chứa thẻ", "Nhặt thẻ xe",
        "Đến biển EXIT trước 18h00", "Đã thoát khỏi tòa A10", "Bạn đã mắc kẹt trong tòa A10"
    };

    void Start()
    {
        if (!atmosphere) atmosphere = FindFirstObjectByType<HorrorAtmosphere>();
        if (fuseObject) fuseObject.SetActive(stage <= Stage.FindFuse);
        // Unlocking enables E interaction; it no longer swings the cabinet open automatically.
        SetCabinetUnlocked(stage >= Stage.FindFuse);
        if (cardObject) cardObject.SetActive(false);
    }

    void Update()
    {
        if (Time.timeScale == 0 || stage >= Stage.Complete) return;
        // Reading and entering codes consume the same 15-minute story budget.
        remainingSeconds = Mathf.Max(0, remainingSeconds - Time.deltaTime);
        if (remainingSeconds <= 0)
        {
            if (PlayerInventory.Instance) PlayerInventory.Instance.Close();
            CloseModal();
            stage = Stage.Failed;
            if (atmosphere) atmosphere.BadEnding();
        }
        if (InputBlocked && Input.GetKeyDown(KeyCode.Escape)) CloseModal();
    }

    public void Notify(string text) { message = text; messageUntil = Time.time + 4; }

    public bool BeginGuardCheck(PlayerMovement player, A10GuardPatrol guard)
    {
        if (guardCheckOpen || !player || stage >= Stage.Complete || remainingSeconds <= 0 || Time.timeScale == 0) return false;
        if (PlayerInventory.Instance) PlayerInventory.Instance.Close();
        if (NoteUI.Instance) NoteUI.Instance.Hide();
        CloseModal();
        oldLock = Cursor.lockState;
        oldCursor = Cursor.visible;
        checkedPlayer = player;
        checkingGuard = guard;
        beforeGuardTimeScale = Time.timeScale;
        guardCheckOpen = true;
        ModalOpen = true;
        Time.timeScale = 0;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        return true;
    }

    void ContinueAfterGuardCheck()
    {
        if (!guardCheckOpen) return;
        if (checkedPlayer) checkedPlayer.ReturnToStart();
        if (checkingGuard) checkingGuard.ResetAfterCheck();
        remainingSeconds = Mathf.Max(0, remainingSeconds - 90f);
        guardCheckOpen = false;
        ModalOpen = false;
        Time.timeScale = beforeGuardTimeScale;
        Cursor.lockState = oldLock;
        Cursor.visible = oldCursor;
        checkedPlayer = null;
        checkingGuard = null;
        if (remainingSeconds <= 0)
        {
            stage = Stage.Failed;
            if (atmosphere) atmosphere.BadEnding();
        }
        else Notify("Đã trở về điểm bắt đầu. Thời gian bị trừ 1 phút 30 giây.");
    }

    public bool Interact(A10QuestInteractable.Kind kind)
    {
        if (PlayerInventory.InputBlocked || stage >= Stage.Complete || remainingSeconds <= 0 || InputBlocked || Time.timeScale == 0 || powerSwitchBusy) return false;
        if (kind == A10QuestInteractable.Kind.Note)
        {
            if (PlayerInventory.Instance) PlayerInventory.Instance.Add("opening-note", "Ghi chú bí ẩn", OpeningNote);
            OpenModal(false);
            if (stage == Stage.ReadNote)
            {
                stage = Stage.FindKey;
                if (atmosphere) atmosphere.FirstAnomaly();
            }
            return false;
        }
        if (kind == A10QuestInteractable.Kind.Keypad)
        {
            if (stage == Stage.EnterCode) OpenModal(true);
            else Notify(stage < Stage.EnterCode ? "Bàn phím chưa có điện." : "Cửa đã được mở.");
            return false;
        }
        Stage required;
        switch (kind)
        {
            case A10QuestInteractable.Kind.Key: required = Stage.FindKey; break;
            case A10QuestInteractable.Kind.Lock: required = Stage.UnlockCabinet; break;
            case A10QuestInteractable.Kind.Fuse: required = Stage.FindFuse; break;
            case A10QuestInteractable.Kind.Switch: required = Stage.RestorePower; break;
            case A10QuestInteractable.Kind.Card: required = Stage.CollectCard; break;
            default: required = Stage.Escape; break;
        }
        if (stage != required) { Notify("Nhiệm vụ hiện tại: " + objectives[(int)stage]); return false; }
        if (kind == A10QuestInteractable.Kind.Fuse && cabinetDoor && !cabinetDoor.isOpen)
        {
            Notify("Nhấn E vào cánh tủ để mở trước khi lấy cầu chì.");
            return false;
        }
        stage = (Stage)((int)stage + 1);
        switch (kind)
        {
            case A10QuestInteractable.Kind.Key:
                if (PlayerInventory.Instance) PlayerInventory.Instance.Add("key", "Chìa khóa", "Chìa khóa mở ổ khóa trên tủ sắt.\nĐến ổ khóa và nhấn E để dùng.");
                break;
            case A10QuestInteractable.Kind.Fuse:
                if (PlayerInventory.Instance) PlayerInventory.Instance.Add("fuse", "Cầu chì", "Cầu chì lấy từ tủ sắt.\nDùng tại công tắc đỏ để khôi phục điện.");
                break;
            case A10QuestInteractable.Kind.Lock:
                if (PlayerInventory.Instance) PlayerInventory.Instance.MarkUsed("key");
                SetCabinetUnlocked(true);
                break;
            case A10QuestInteractable.Kind.Switch:
                if (PlayerInventory.Instance) PlayerInventory.Instance.MarkUsed("fuse");
                if (atmosphere) atmosphere.RestorePower();
                break;
            case A10QuestInteractable.Kind.Card:
                if (PlayerInventory.Instance) PlayerInventory.Instance.Add("parking-card", "Thẻ xe", "Đã tìm lại thẻ xe.\nMang thẻ tới lối EXIT trước 18 giờ để thoát khỏi tòa A10.");
                if (atmosphere) atmosphere.CollectParkingCard();
                break;
            case A10QuestInteractable.Kind.Exit:
                if (atmosphere) atmosphere.GoodEnding();
                break;
        }
        Notify(objectives[(int)stage]);
        return kind == A10QuestInteractable.Kind.Key || kind == A10QuestInteractable.Kind.Lock ||
            kind == A10QuestInteractable.Kind.Fuse || kind == A10QuestInteractable.Kind.Card;
    }

    public void ActivatePowerSwitch(PowerSwitchAnimation animation)
    {
        if (powerSwitchBusy || InputBlocked || remainingSeconds <= 0 || Time.timeScale == 0 || stage >= Stage.Complete) return;
        if (stage != Stage.RestorePower)
        {
            Notify(stage < Stage.RestorePower ? "Cần tìm và lấy cầu chì trước khi bật công tắc." : "Điện đã được khôi phục.");
            return;
        }
        if (!animation || !animation.CanAnimate)
        {
            Notify("Công tắc chưa được gán phần nút bấm để chạy animation.");
            return;
        }
        powerSwitchBusy = true;
        activeSwitch = animation;
        Notify("Đang lắp cầu chì và bật điện...");
        powerSequence = StartCoroutine(ActivatePowerSequence(animation));
    }

    IEnumerator ActivatePowerSequence(PowerSwitchAnimation animation)
    {
        yield return animation.PlayActivation();
        powerSwitchBusy = false;
        powerSequence = null;
        activeSwitch = null;
        if (stage == Stage.RestorePower && remainingSeconds > 0)
            Interact(A10QuestInteractable.Kind.Switch);
    }

    void SetCabinetUnlocked(bool unlocked)
    {
        if (questCabinet)
        {
            cabinetInteraction = questCabinet;
            cabinetDoor = questCabinet.door;
            questCabinet.enabled = true;
            questCabinet.SetLocked(!unlocked);
            return;
        }
        if (!cabinetDoor) return;
        // TuSat's pivot is a direct child of the cabinet root, alongside its other leaf.
        var root = cabinetDoor.transform.parent;
        if (root)
        {
            if (!cabinetInteraction) cabinetInteraction = root.GetComponent<CabinetInteraction>();
            if (!cabinetInteraction) cabinetInteraction = root.gameObject.AddComponent<CabinetInteraction>();
            cabinetInteraction.door = cabinetDoor;
            cabinetInteraction.enabled = true;
            cabinetInteraction.SetLocked(!unlocked);
        }
        cabinetDoor.enabled = true;
        cabinetDoor.interactionLocked = !unlocked;
    }

    void OpenModal(bool keypad)
    {
        oldLock = Cursor.lockState;
        oldCursor = Cursor.visible;
        keypadOpen = keypad;
        noteOpen = !keypad;
        enteredCode = "";
        ModalOpen = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void CloseModal()
    {
        if (!InputBlocked) return;
        noteOpen = keypadOpen = ModalOpen = false;
        Cursor.lockState = oldLock;
        Cursor.visible = oldCursor;
    }
    void OnDisable()
    {
        if (guardCheckOpen)
        {
            guardCheckOpen = false;
            ModalOpen = false;
            Time.timeScale = beforeGuardTimeScale;
            Cursor.lockState = oldLock;
            Cursor.visible = oldCursor;
        }
        CloseModal();
        if (powerSequence != null) StopCoroutine(powerSequence);
        if (activeSwitch) activeSwitch.CancelActivation();
        powerSequence = null;
        activeSwitch = null;
        powerSwitchBusy = false;
    }

    void SubmitCode()
    {
        if (enteredCode != doorCode) { Notify("Sai mã. Xem lại giờ kết thúc tiết học trong ghi chú."); enteredCode = ""; return; }
        CloseModal();
        stage = Stage.CollectCard;
        if (cardObject) cardObject.SetActive(true);
        if (finalDoor && !finalDoor.isOpen) finalDoor.Toggle();
        Notify("Đã mở khóa. Tìm thẻ xe trong phòng.");
    }

    void OnGUI()
    {
        if (guardCheckOpen)
        {
            using (HorrorUI.Begin())
            {
                var modal = HorrorUI.Modal("Bạn đã bị bảo vệ kiểm tra", "");
                if (HorrorUI.Button(new Rect(modal.x + 130, modal.y + 448, 300, 48), "Tiếp tục", true))
                    ContinueAfterGuardCheck();
            }
            return;
        }
        if (PlayerInventory.IsOpen) return;
        using (HorrorUI.Begin())
        {
            var hud = new Rect(24, 24, 348, 112);
            HorrorUI.Frame(hud);
            HorrorUI.Text(new Rect(42, 37, 310, 20), "LỜI NGUYỀN TÒA A10", 17, true);
            HorrorUI.Text(new Rect(42, 65, 306, 49), objectives[(int)stage], 17);
            var timer = new Rect(HorrorUI.Width - 160, 24, 136, 83);
            bool urgent = remainingSeconds <= 120;
            HorrorUI.Frame(timer, urgent);
            HorrorUI.Text(new Rect(timer.x + 12, 34, 112, 20), "TRƯỚC 18 GIỜ", 11,
                color: HorrorUI.Muted, align: TextAnchor.MiddleCenter);
            string time = Mathf.FloorToInt(remainingSeconds / 60).ToString("00") + ":" + Mathf.FloorToInt(remainingSeconds % 60).ToString("00");
            HorrorUI.Text(new Rect(timer.x + 12, 54, 112, 39), time, 30, true,
                urgent ? HorrorUI.Red : HorrorUI.Ivory, TextAnchor.MiddleCenter);

            if (stage >= Stage.Complete)
            {
                var ending = new Rect((HorrorUI.Width - 560) / 2, (HorrorUI.Height - 170) / 2, 560, 170);
                HorrorUI.Frame(ending, true);
                HorrorUI.Text(new Rect(ending.x + 24, ending.y + 30, 512, 45),
                    stage == Stage.Complete ? "ĐÃ THOÁT KHỎI A10" : "18 GIỜ — QUÁ MUỘN", 29, true,
                    align: TextAnchor.MiddleCenter);
                HorrorUI.Text(new Rect(ending.x + 34, ending.y + 93, 492, 48),
                    stage == Stage.Complete ? "Nhưng… ai đã lấy chiếc thẻ khỏi bàn?" : "Bạn vẫn còn ở bên trong. Phí gửi xe đã tăng.",
                    17, color: HorrorUI.Muted, align: TextAnchor.MiddleCenter);
            }
            if (Time.time < messageUntil)
            {
                float width = Mathf.Min(620, HorrorUI.Width - 48);
                var toast = new Rect((HorrorUI.Width - width) / 2, HorrorUI.Height - 100, width, 66);
                HorrorUI.Frame(toast, true);
                HorrorUI.Text(new Rect(toast.x + 20, toast.y + 10, width - 40, 46), message, 17,
                    align: TextAnchor.MiddleCenter);
            }
            if (!InputBlocked) return;
            bool previousEnabled = GUI.enabled;
            GUI.enabled = Time.timeScale > 0;
            var modal = HorrorUI.Modal(noteOpen ? "MẢNH GIẤY ĐỂ LẠI" : "KHÓA ĐIỆN TỬ", noteOpen ? "MANH MỐI / TÒA A10" : "PHÒNG CUỐI HÀNH LANG");
            if (noteOpen)
            {
                HorrorUI.Text(new Rect(modal.x + 32, modal.y + 118, 496, 308),
                    OpeningNote, 17);
            }
            else
            {
                var code = new Rect(modal.x + 32, modal.y + 114, 496, 62);
                HorrorUI.Frame(code);
                HorrorUI.Text(code, string.Join("   ", enteredCode.PadRight(4, '_').ToCharArray()), 28, true,
                    align: TextAnchor.MiddleCenter);
                for (int row = 0; row < 3; row++)
                    for (int col = 0; col < 3; col++)
                    {
                        string digit = (row * 3 + col + 1).ToString();
                        if (HorrorUI.Button(new Rect(modal.x + 32 + col * 170, modal.y + 192 + row * 56, 156, 46), digit)
                            && enteredCode.Length < 4) enteredCode += digit;
                    }
                if (HorrorUI.Button(new Rect(modal.x + 32, modal.y + 360, 156, 46), "XÓA")) enteredCode = "";
                if (HorrorUI.Button(new Rect(modal.x + 202, modal.y + 360, 156, 46), "0") && enteredCode.Length < 4) enteredCode += "0";
                if (HorrorUI.Button(new Rect(modal.x + 372, modal.y + 360, 156, 46), "MỞ KHÓA", true)) SubmitCode();
                if (Time.time < messageUntil)
                {
                    HorrorUI.Text(new Rect(modal.x + 32, modal.y + 416, 496, 42), message, 14,
                        color: HorrorUI.Red, align: TextAnchor.MiddleCenter);
                }
            }
            if (HorrorUI.Button(new Rect(modal.x + 130, modal.y + 472, 300, 44), "ĐÓNG  ·  ESC")) CloseModal();
            GUI.enabled = previousEnabled;
        }
    }
}
