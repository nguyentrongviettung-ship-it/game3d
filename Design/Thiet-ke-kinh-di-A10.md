# Thiết kế ánh sáng và âm thanh Lời Nguyền Tòa A10

Thiết kế bổ sung cho game Escape Room góc nhìn thứ nhất, bối cảnh tầng 4 lúc 17h45–18h00, dựa trên Baocao.docx. Cảm giác sợ đến từ không gian trường học quen thuộc dần sai lệch. Thực thể chỉ được gợi qua tiếng động và bóng thoáng; không bổ sung chiến đấu hay thay đổi câu đố.

## Ánh sáng tổng thể

Ban đầu dùng nắng cuối chiều vàng nhạt ở cửa sổ và đèn tuýp trắng hơi xanh bên trong. Khi lời nguyền xuất hiện, giảm ánh sáng hành lang, giữ từng vùng sáng cách nhau bởi khoảng tối. Vùng sáng có chức năng dẫn đường, khoảng tối tạo sự bất an. Không nhuộm toàn cảnh đỏ và không làm tối đến mức mất số phòng hoặc manh mối.

Các giá trị dưới đây là điểm bắt đầu để chỉnh trong Game View, chưa phải thông số đã kiểm chứng trên cảnh hiện tại. Với URP, so sánh bằng mắt ở cùng exposure; cường độ phụ thuộc vật liệu và bố trí đèn.

| Lớp ánh sáng | Màu gợi ý | Bố trí và thông số khởi đầu |
| --- | --- | --- |
| Nắng cuối chiều | #F5BD83 | Directional Light cường độ 0.25–0.5; kiểm tra không xuyên tường |
| Đèn hành lang | #BFD6D9 | Point/Spot tại đèn trần thực tế, range 5–7 m, intensity thử 0.8–1.5 |
| Đèn manh mối | #E8DEC6 | Vùng sáng mềm gần bàn, bảng và ổ khóa; luôn đủ đọc |
| Đèn thoát hiểm | #8AAE91 | Nhẹ, ổn định, độc lập nguồn điện chính |
| Đèn phòng điện | #CFB07D | Một vùng sáng hẹp để thấy cầu chì và cầu dao |

Giữ ánh sáng nền đủ để thấy hình khối tường và cửa. Đèn khẩn cấp và đèn manh mối không nằm trong nhóm bị cắt điện. Chỉ 1–2 đèn realtime gần người chơi đổ bóng; những đèn còn lại dùng không bóng hoặc bake sau khi chốt hình học. Không thay đổi toàn bộ lighting của MainScene trước khi kiểm tra từng tầng vì cảnh chứa nhiều tầng và rất nhiều đối tượng.

## Diễn tiến chín màn

| Màn | Ánh sáng | Âm thanh và kích hoạt |
| --- | --- | --- |
| 1 Quay lại A10 | Nắng chiều và đèn trường học ổn định | Tiếng gió ngoài cửa, điện và quạt nhẹ; chưa có âm thanh ma ám |
| 2 Chiếc thẻ biến mất | Sau khi đọc giấy và rời phòng, đèn dịu xuống rồi trở lại trong 0.7 giây | Cửa đóng phía sau, sau đó 1 giây có tiếng ghế dịch từ trong phòng; chỉ một lần |
| 3 Chiếc tủ bị khóa | Giữ rõ bốn vị trí chứa số; nền phòng tối hơn bàn | Nhập sai dùng tiếng khóa khô nhỏ; đúng dùng tiếng chốt mở rõ, tránh âm thanh hù khi đang suy luận |
| 4 Hành lang không lối ra | Mỗi vòng lặp đổi một cụm đèn; giữ quy tắc nhận diện đường đúng | Bước chân xa phát sau lưng khi qua mốc; vòng sau ngừng tiếng điện 1–2 giây trước sự kiện |
| 5 Khôi phục điện | Tắt nhóm đèn hành lang; khi sửa đúng bật lần lượt mỗi 0.35 giây | Tiếng cầu dao rồi điện trở lại; bóng cuối hành lang là phần cần bố trí thêm trong cảnh |
| 6 Mê cung A10 | Nhánh đúng có đèn ổn định theo quy tắc của câu đố; nhánh khác biến đổi nhẹ | Nhánh đúng có tiếng điện nhất quán; âm thanh chỉ hỗ trợ, vẫn giải được khi tắt tiếng |
| 7 Phòng người mất tích | Ánh sáng bàn giấy rõ, phần phòng còn lại tối mềm | Nền gần im lặng; một tiếng gõ phía ngoài sau khi đóng ghi chú, không che chữ hoặc khóa điều khiển |
| 8 Tìm lại thẻ xe | Chỉ cắt điện sau khi Inventory xác nhận nhặt thẻ; giữ đèn khẩn cấp | Một tiếng cắt điện, lớp căng thẳng tăng dần; không phát lại khi tương tác vật đã nhặt |
| 9 Final Escape | Đèn phía sau tắt bằng trigger theo đường đi; phía trước còn chỉ dẫn | Nhịp căng thẳng tăng; Good Ending giảm nền, Bad Ending chuông 18h00 rồi bước chân tiến gần |

Không dùng thời gian chạy từ đầu scene để tự chuyển màn: tiến trình phải bám các điều kiện nhiệm vụ trong báo cáo. Không dùng trigger đi qua thay cho xác nhận cầu chì hoặc thẻ xe.

## Thiết kế âm thanh

Chia thành ba lớp: nền tòa nhà liên tục, lớp căng thẳng tăng theo nhiệm vụ, âm thanh sự kiện có vị trí. Nền và nhạc là 2D; bước chân lạ, ghế, cửa và cầu dao là nguồn 3D đặt tại vật thể hoặc cuối hành lang. Nguồn 3D thử minDistance 2 m, maxDistance 22 m, Doppler 0. Nghe thử qua tường: spatial audio mặc định chưa mô phỏng tường che tiếng, cần chỉnh âm lượng hoặc bổ sung raycast/low-pass ở giai đoạn sau.

Nền khoảng 15–25% âm lượng, lớp căng thẳng tối đa 35%, sự kiện tối đa 65% trước hệ số âm lượng tổng. Đây là hệ số Unity, không phải mức dB đã đo. Giữ khoảng lặng trước những sự kiện lớn; mỗi khu vực chỉ một sự kiện chính, tránh bước vài mét lại bị hù. Không để nhiều âm thanh lớn chồng nhau.

Danh sách tài nguyên cần chuẩn bị: building_hum_loop, wind_window_loop, fluorescent_hum_loop, tension_loop, distant_footsteps, chair_drag, door_creak, door_close, keypad_error, unlock, power_cut, power_return, bell_1800. Dùng bản thu tự tạo hoặc tài nguyên có quyền sử dụng. Dự án hiện chưa có clip âm thanh; các ô clip để trống và không phát tiếng cho đến khi gán tài nguyên. Không coi script là âm thanh hoàn thiện.

## Bộ công cụ đã thêm

1. Mở scene gameplay đang dùng, chọn menu **Tools > A10 > Create Horror Atmosphere**. Công cụ tạo đối tượng điều khiển cùng ba nguồn âm thanh, có Undo và chưa tự lưu scene.
2. Trong Inspector của A10 Horror Atmosphere, kéo các đèn hành lang vào Corridor Lights theo thứ tự dọc tuyến. Không đưa đèn thoát hiểm, đèn manh mối hay Directional Light vào danh sách.
3. Gán các clip Building Hum, Tension Loop, Power Cut, Power Return, Distant Steps, Final Bell. Di chuyển đối tượng con Distant event đến vị trí phát tiếng. Với nhiều vị trí, dùng AudioSource riêng tại từng vật thể và UnityEvent gọi Play.
4. Tạo object vùng sự kiện, thêm HorrorEventTrigger, chỉnh BoxCollider bao lấy lối đi. Rigidbody phải kinematic, tắt gravity, collider bật Is Trigger. Kéo bộ điều khiển vào On Player Enter rồi chọn FirstAnomaly hoặc PlayDistantSteps. Trigger nhận diện PlayerMovement trên nhân vật, mặc định chạy một lần mỗi lượt scene.
5. Hệ thống nhiệm vụ gọi RestorePower sau khi sửa cầu dao hợp lệ; gọi CollectParkingCard sau khi đã xác nhận sở hữu thẻ; gọi GoodEnding/BadEnding từ hệ thống kết thúc. Chưa có QuestManager/Inventory/Timer trong các script gameplay đã kiểm tra nên chưa nối tự động những điều kiện này.
6. Để đèn tắt sau lưng trong Final Escape, dùng trigger theo từng đoạn, On Player Enter gọi Light GameObject.SetActive(false) của cụm phía sau. Không gọi CutPower trên mọi trigger vì sẽ tắt cả đèn phía trước.

HorrorAtmosphere chỉ quản lý các đèn được gán, nền âm thanh, độ căng thẳng và các chuỗi giảm sáng/khôi phục điện. Nó không tự đổi môi trường hoặc can thiệp cửa, ghi chú, đồng hồ. Khi Time.timeScale bằng 0, chuỗi ánh sáng và âm thanh dừng. Reduced Flicker mặc định bật, dùng một nhịp giảm sáng chậm thay cho chớp nhanh. Master Volume có thể nối vào slider Options; Reduced Flicker nối vào toggle. Cần làm thêm giao diện Options nếu muốn người chơi tự chỉnh.

## Kiểm tra trong Unity trước khi nghiệm thu

- Game View: đọc được toàn bộ mã số, ghi chú, ổ khóa ở từng trạng thái điện; tìm được lối ra khi mất điện.
- Đi qua trigger nhiều lần và với nhiều collider: sự kiện một lần không lặp; vật thể thường không kích hoạt.
- Nhặt thẻ thất bại hoặc thiếu cầu chì: chưa cắt/khôi phục điện; thử gọi liên tiếp các sự kiện để kiểm tra chuỗi cũ dừng đúng.
- Pause giữa giảm sáng và bật điện tuần tự: ánh sáng và tiếng dừng; Resume tiếp tục.
- Thử bằng tai nghe và loa: nhận ra hướng bước chân, nền không che tiếng cửa; tắt tiếng vẫn giải được mê cung.
- Chạy trên máy mục tiêu: kiểm tra tốc độ khung hình trước và sau khi thêm đèn; giảm số bóng realtime nếu chậm.
- Build Settings hiện đang trỏ SampleScene. Xác nhận scene gameplay đúng trước khi đổi danh sách build; công cụ không tự đổi mục này.

Trạng thái bàn giao: có bản thiết kế và script hỗ trợ để tích hợp; chưa đặt đèn/trigger trực tiếp trong scene, chưa có tài nguyên âm thanh và chưa nghiệm thu hình ảnh hoặc âm thanh trong Play Mode.
