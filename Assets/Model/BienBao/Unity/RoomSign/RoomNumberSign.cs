using TMPro;
using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class RoomNumberSign : MonoBehaviour
{
    [Tooltip("So phong, vi du: 402, 403, A201")]
    [SerializeField] private string roomNumber = "402";
    [SerializeField] private TMP_Text numberText;
    private string lastValue;
    private TMP_Text lastText;

    public string RoomNumber
    {
        get => roomNumber;
        set { roomNumber = value ?? string.Empty; Refresh(); }
    }
    public void SetRoomNumber(string value) => RoomNumber = value;
    public void SetRoomNumber(int value) => RoomNumber = value.ToString();
    public void Configure(TMP_Text target) { numberText = target; Refresh(); }
    private void OnEnable() => Refresh();
    private void Update()
    {
        if (lastValue != roomNumber || lastText != numberText) Refresh();
    }
    public void Refresh()
    {
        if (!numberText) return;
        numberText.text = roomNumber ?? string.Empty;
        lastValue = roomNumber;
        lastText = numberText;
    }
}
