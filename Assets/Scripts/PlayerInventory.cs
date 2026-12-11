using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-20)]
public class PlayerInventory : MonoBehaviour
{
    public sealed class Item
    {
        public string id, title, description;
        public bool used;
    }
    public static PlayerInventory Instance { get; private set; }
    public static bool IsOpen => Instance && Instance.open;
    static int closedFrame = -1;
    public static bool InputBlocked => IsOpen || closedFrame == Time.frameCount;
    public KeyCode inventoryKey = KeyCode.I;
    public KeyCode flashlightKey = KeyCode.F;
    readonly List<Item> items = new List<Item>();
    bool open, flashlightOn;
    int selected;
    Vector2 scroll;
    Vector2 detailScroll;
    CursorLockMode oldLock;
    bool oldCursor;
    Light beam;
    Transform heldFlashlight;
    float flashlightPoseWeight;
    PlayerController controller;
    A10PlayerAvatar avatar;
    A10QuestManager quests;

    void Awake() { Instance = this; closedFrame = -1; }
    void Start()
    {
        controller = GetComponent<PlayerController>();
        avatar = GetComponentInChildren<A10PlayerAvatar>();
        quests = FindFirstObjectByType<A10QuestManager>();
    }
    public bool Has(string id) => items.Exists(item => item.id == id);
    public void Add(string id, string title, string description)
    {
        if (Has(id)) return;
        items.Add(new Item { id = id, title = title, description = description });
        if (quests) quests.Notify("Đã lưu vào túi đồ: " + title + " · Nhấn I để xem lại.");
    }
    public void MarkUsed(string id)
    {
        var item = items.Find(value => value.id == id);
        if (item != null) item.used = true;
    }
    void Update()
    {
        if (quests && quests.stage >= A10QuestManager.Stage.Complete) { Close(); return; }
        if (Time.timeScale == 0) return;
        if (open)
        {
            if (Input.GetKeyDown(inventoryKey) || Input.GetKeyDown(KeyCode.Escape)) Close();
            else if (Input.GetKeyDown(flashlightKey)) ToggleFlashlight();
            return;
        }
        if (NoteUI.IsOpen || A10QuestManager.ModalOpen) return;
        if (Input.GetKeyDown(inventoryKey))
        {
            oldLock = Cursor.lockState; oldCursor = Cursor.visible;
            open = true;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }
        else if (Input.GetKeyDown(flashlightKey)) ToggleFlashlight();
    }
    public void Close()
    {
        if (!open) return;
        open = false; closedFrame = Time.frameCount;
        Cursor.lockState = oldLock; Cursor.visible = oldCursor;
    }
    public void ToggleFlashlight()
    {
        if (!Has("flashlight"))
        {
            if (quests) quests.Notify("Bạn chưa nhặt đèn pin.");
            return;
        }
        if (!heldFlashlight)
        {
            var pickup = FindFirstObjectByType<FlashlightPickup>(FindObjectsInactive.Include);
            if (pickup) RegisterFlashlightModel(pickup.transform);
        }
        if (!beam)
        {
            var lamp = new GameObject("Player Flashlight Beam");
            lamp.transform.SetParent(heldFlashlight ? heldFlashlight : transform, false);
            if (heldFlashlight) lamp.transform.localPosition = new Vector3(0, 0, 0.175f);
            beam = lamp.AddComponent<Light>();
            beam.type = LightType.Spot;
            beam.range = 20;
            beam.spotAngle = 52;
            beam.innerSpotAngle = 28;
            beam.intensity = 7;
            beam.color = new Color(1, 0.94f, 0.82f);
            beam.shadows = LightShadows.Soft;
            int layer = LayerMask.NameToLayer("LocalPlayerAvatar");
            if (layer >= 0) beam.cullingMask &= ~(1 << layer);
        }
        flashlightOn = !flashlightOn;
        if (heldFlashlight) heldFlashlight.gameObject.SetActive(flashlightOn);
        beam.enabled = flashlightOn;
    }

    public void RegisterFlashlightModel(Transform pickup)
    {
        if (heldFlashlight || !pickup) return;
        if (!avatar) avatar = GetComponentInChildren<A10PlayerAvatar>();
        if (!avatar || !avatar.RightHand) return;
        heldFlashlight = new GameObject("Flashlight - Right Hand").transform;
        heldFlashlight.SetParent(avatar.RightHand, false);
        // Copy only the flashlight geometry/materials, never its pickup script or colliders.
        foreach (var mesh in pickup.GetComponentsInChildren<MeshFilter>(true))
        {
            var sourceRenderer = mesh.GetComponent<MeshRenderer>();
            if (!mesh.sharedMesh || !sourceRenderer) continue;
            var part = new GameObject(mesh.name);
            part.transform.SetParent(heldFlashlight, false);
            part.transform.localPosition = pickup.InverseTransformPoint(mesh.transform.position);
            part.transform.localRotation = Quaternion.Inverse(pickup.rotation) * mesh.transform.rotation;
            Vector3 sourceScale = mesh.transform.lossyScale, rootScale = pickup.lossyScale;
            part.transform.localScale = new Vector3(sourceScale.x / rootScale.x,
                sourceScale.y / rootScale.y, sourceScale.z / rootScale.z);
            part.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
            part.AddComponent<MeshRenderer>().sharedMaterials = sourceRenderer.sharedMaterials;
            // Keep the local camera's avatar visibility behavior for the equipped flashlight.
            int avatarLayer = LayerMask.NameToLayer("LocalPlayerAvatar");
            part.layer = avatarLayer >= 0 ? avatarLayer : gameObject.layer;
        }
        if (beam)
        {
            beam.transform.SetParent(heldFlashlight, false);
            beam.transform.localPosition = new Vector3(0, 0, 0.175f);
            beam.transform.localRotation = Quaternion.identity;
        }
        heldFlashlight.gameObject.SetActive(false);
    }

    // Called after the avatar finishes its arm/locomotion animation, avoiding one-frame hand lag.
    public void UpdateHeldFlashlight(float dt)
    {
        if (!avatar || !heldFlashlight || !controller || !controller.playerCamera) return;
        flashlightPoseWeight = Mathf.MoveTowards(flashlightPoseWeight, flashlightOn ? 1 : 0, dt * 6);
        Vector3 grip = avatar.EyePosition + transform.right * 0.26f + transform.forward * 0.38f + Vector3.up * 0.08f;
        avatar.AimFlashlightArm(grip, flashlightPoseWeight);
        if (!flashlightOn) return;
        Transform camera = controller.playerCamera.transform;
        Vector3 origin = avatar.RightHand.position;
        Vector3 direction = (camera.position + camera.forward * 20 - origin).normalized;
        heldFlashlight.position = origin + direction * 0.025f;
        heldFlashlight.rotation = Quaternion.LookRotation(direction);
        Vector3 scale = avatar.RightHand.lossyScale;
        heldFlashlight.localScale = new Vector3(1 / Mathf.Max(0.001f, Mathf.Abs(scale.x)),
            1 / Mathf.Max(0.001f, Mathf.Abs(scale.y)), 1 / Mathf.Max(0.001f, Mathf.Abs(scale.z)));
    }
    void LateUpdate()
    {
        if (heldFlashlight) return;
        if (!beam || !flashlightOn || !controller || !controller.playerCamera) return;
        Transform camera = controller.playerCamera.transform;
        Vector3 origin = avatar ? avatar.EyePosition : camera.position;
        beam.transform.position = origin;
        // Emit from the player, so the shoulder camera cannot shine through a nearby wall.
        beam.transform.rotation = Quaternion.LookRotation(camera.position + camera.forward * 20 - origin);
    }
    void OnGUI()
    {
        if (!open) return;
        using (HorrorUI.Begin())
        {
            Rect modal = HorrorUI.Modal("TÚI ĐỒ", "VẬT PHẨM VÀ MANH MỐI ĐÃ THU THẬP");
            if (items.Count == 0)
                HorrorUI.Text(new Rect(modal.x + 32, modal.y + 130, 496, 180), "Túi đồ còn trống.\nNhìn vào vật phẩm và nhấn E để nhặt.", 18);
            else
            {
                selected = Mathf.Clamp(selected, 0, items.Count - 1);
                Rect list = new Rect(modal.x + 24, modal.y + 116, 202, 330);
                scroll = GUI.BeginScrollView(list, scroll, new Rect(0, 0, 182, Mathf.Max(330, items.Count * 58)));
                for (int i = 0; i < items.Count; i++)
                    if (HorrorUI.Button(new Rect(0, i * 58, 182, 48), items[i].title, selected == i))
                    { selected = i; detailScroll = Vector2.zero; }
                GUI.EndScrollView();
                Item item = items[selected];
                HorrorUI.Text(new Rect(modal.x + 246, modal.y + 122, 280, 46), item.title, 22, true);
                var textStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
                float textHeight = Mathf.Max(218, textStyle.CalcHeight(new GUIContent(item.description), 254));
                detailScroll = GUI.BeginScrollView(new Rect(modal.x + 246, modal.y + 178, 280, 218),
                    detailScroll, new Rect(0, 0, 254, textHeight));
                HorrorUI.Text(new Rect(0, 0, 254, textHeight), item.description, 16);
                GUI.EndScrollView();
                HorrorUI.Text(new Rect(modal.x + 246, modal.y + 404, 280, 22),
                    item.used ? "ĐÃ SỬ DỤNG · LƯU TRONG NHẬT KÝ" : "ĐÃ THU THẬP", 11, color: HorrorUI.Muted);
                if (item.id == "flashlight" && HorrorUI.Button(new Rect(modal.x + 246, modal.y + 434, 280, 34),
                    flashlightOn ? "TẮT ĐÈN PIN · F" : "BẬT ĐÈN PIN · F", true)) ToggleFlashlight();
            }
            if (HorrorUI.Button(new Rect(modal.x + 130, modal.y + 480, 300, 40), "ĐÓNG · I / ESC")) Close();
        }
    }
    void OnDisable()
    {
        Close(); if (beam) beam.enabled = false; flashlightOn = false;
        if (heldFlashlight) heldFlashlight.gameObject.SetActive(false);
    }
    void OnDestroy()
    {
        if (heldFlashlight) Destroy(heldFlashlight.gameObject);
        if (Instance == this) Instance = null;
    }
}
