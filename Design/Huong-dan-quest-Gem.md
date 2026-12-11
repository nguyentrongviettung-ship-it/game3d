# Chuỗi nhiệm vụ sử dụng model Gem

## Bố trí đã lưu trong MainScene

Scene Assets/Scenes/MainScene.unity đã có nhóm prefab **A10 Quest Route - MainScene**, gồm đủ tám điểm nhiệm vụ. Không cần chạy Create Gem Quest Route lần nữa trong scene này.

| Vật | Điểm bố trí trong map |
| --- | --- |
| Ghi chú | Bàn giáo viên trong nhóm Phong01 (2), cuối nhánh hành lang có tọa độ z âm |
| Chìa khóa | Bàn giáo viên trong Phong2, gần khu hai tủ sắt |
| Ổ khóa | Trước tay nắm tủ TuSat trong Phong2 |
| Cầu chì | Ngăn tủ bên cánh mở; hiện sẵn ngay từ đầu, chỉ nhặt sau khi mở khóa và mở cánh tủ |
| Công tắc đỏ | Gần cửa kính dẫn vào khu Phong2 |
| Bàn phím | Cạnh cửa hai cánh của phòng cuối, phía đối diện hành lang |
| Thẻ xe | Bàn giáo viên trong nhóm Phong01; ẩn cho tới khi nhập mã đúng |
| EXIT | Lối cầu thang gần vị trí xuất phát của Player |

Tủ và hai cánh cửa phòng cuối không nhận E trực tiếp trước khi giải nhiệm vụ. Sau khi dùng chìa khóa, ổ khóa biến mất và cánh tủ nhận tương tác E để người chơi tự mở hoặc đóng. QuestManager mở một cánh cửa phòng cuối sau khi nhập mã 1745. Đồ nội thất được tạo kèm trong prefab quest cũ được ẩn riêng trên instance trong scene; đồ nội thất gốc của map vẫn giữ nguyên. Chi tiết tọa độ lưu ở Quest-map-positions.json.

Bố trí được ghi trực tiếp vào dữ liệu scene và đã kiểm tra tham chiếu prefab, cửa và tám loại vật phẩm. Unity chạy nền chưa khởi động thành công, vì vậy chưa xác nhận bằng hình ảnh hoặc Play Mode về vị trí trên bề mặt bàn, hướng model và đường đi. Bản scene trước thay đổi nằm trong Temp/QuestPlacement/MainScene.before-quest.unity. Nếu Unity đang giữ scene cũ trong bộ nhớ, tải lại MainScene từ ổ đĩa trước khi chơi để tránh ghi đè thay đổi.

## Nội dung đã cài đặt

| Bước | Model có sẵn | Hành động và điều kiện |
| --- | --- | --- |
| 1 | ghi_chu.blend | E đọc giấy, mở nhiệm vụ tìm chìa khóa; có thể đọc lại |
| 2 | chia_khoa.blend | Nhặt chìa khóa cạnh chồng sách; biến mất sau khi nhặt |
| 3 | OKhoa.blend | Có chìa mới mở khóa; ổ khóa biến mất, cánh tủ nhận E nhưng chưa tự mở |
| 4 | CauChi.blend | Cầu chì hiện sẵn trong tủ; mở cánh tủ rồi nhặt để chuyển sang sửa điện |
| 5 | cong_tac_do.blend | Lắp cầu chì và bật điện trong cùng một tương tác; mở quyền nhập mã |
| 6 | BanPhim_NhapMa.blend | E mở bàn phím, bấm mã 1745; sai mã không chuyển nhiệm vụ |
| 7 | the_xe.blend | Thẻ hiện sau khi nhập mã đúng; nhặt thẻ kích hoạt mất điện nếu đã nối bộ điều khiển kinh dị |
| 8 | bien_exit.blend | E tại EXIT khi có thẻ và còn giờ để hoàn thành |

Có bảng nhiệm vụ, hướng dẫn E và đồng hồ 15 phút. Ghi chú cung cấp manh mối 17 giờ 45. Đọc ghi chú và nhập mã vẫn tiêu tốn thời gian; Time.timeScale = 0 dừng đồng hồ. Hết giờ khóa tương tác nhiệm vụ và chuyển thất bại. Chưa có lưu tiến trình hoặc nút chơi lại; mở lại scene để thử từ đầu.

## Đưa vào map hiện tại

1. Mở MainScene hoặc scene thực sự dùng để chơi. Chọn một object tại khu vực muốn bắt đầu chuỗi nhiệm vụ.
2. Chọn **Tools > A10 > Create Gem Quest Route**. Công cụ tạo nhóm A10 Quest Route tại vị trí object đã chọn; nếu không chọn thì đặt ở gốc thế giới. Có thể Undo toàn bộ thao tác. Công cụ không tự lưu scene.
3. Các vật có vị trí mẫu cách nhau khoảng 3 m. Kéo trực tiếp model ghi chú, chìa khóa, ổ khóa, cầu chì, công tắc, bàn phím, thẻ và EXIT vào vị trí mong muốn. Không tạo sẵn bàn, sách hoặc tủ kê bên dưới. Có thể đặt vật lên đồ nội thất đã có trong map.
4. Nhân vật cần PlayerMovement, PlayerController và camera; khoảng tương tác mặc định 3 m. BoxCollider nằm trực tiếp trên từng mesh của model và vừa theo kích thước mesh, có độ dày tối thiểu 1 cm cho vật mỏng. Phần tương tác nằm trên gốc model: kéo, xoay hoặc đổi kích thước model thì collider đi theo. Không cần tag đặc biệt.
5. Nếu có cửa thật: gán DoorInteraction của cửa tủ vào Cabinet Door và cửa phòng thẻ vào Final Door trên A10QuestManager. Để cửa không bị mở bằng E trước khi giải nhiệm vụ, tắt component DoorInteraction đó trong Inspector; lời gọi Toggle từ manager vẫn điều khiển cửa. Đóng sẵn cửa lúc bắt đầu. Tủ model được tạo mặc định là đồ trang trí, chưa tách cánh hoặc làm animation.
6. Nếu đã có HorrorAtmosphere trong scene, công cụ tự nối tham chiếu. Nếu tạo sau thì kéo vào ô Atmosphere. Tại bước sửa điện gọi RestorePower, nhặt thẻ gọi CollectParkingCard, kết thúc gọi GoodEnding hoặc BadEnding. Cần gán đèn và audio theo bản thiết kế kinh dị.
7. Lưu scene, nhấn Play và làm từ ghi chú. Nếu muốn dùng lại bố trí mẫu, chọn **Tools > A10 > Build Gem Quest Prefab** để tạo Assets/Prefabs/A10QuestRoute.prefab; prefab chỉ có sau khi lệnh chạy thành công trong Unity.

Không tạo model thay thế khi file Blender chưa import được: công cụ báo rõ model thiếu và hủy nhóm đang tạo. Nếu Unity chưa nhận model .blend, kiểm tra việc import Blender trước khi tạo quest.

Với bộ quest đã tạo theo cấu trúc cũ, Unity sẽ tự chuyển collider và tương tác sang model sau khi biên dịch script trong Edit Mode. Cũng có thể chọn **Tools > A10 > Move Quest Colliders Onto Models**. Việc chuyển giữ nguyên vị trí model, liên kết cầu chì/thẻ và đồ trang trí đã bố trí; scene có thay đổi sẽ chờ bạn lưu. Những nhóm trống cũ được giữ lại để tránh mất bố cục tùy chỉnh. Prefab A10QuestRoute có sẵn cũng được cập nhật cấu trúc khi công cụ chạy.

## Phạm vi và kiểm tra

Trạng thái tuyến nhiệm vụ đóng vai trò kiểm tra sở hữu chìa khóa, cầu chì và thẻ xe trong chuỗi tuyến tính này. Chưa phải kho đồ tổng quát có nhiều loại vật phẩm. Các đồ vật nhiệm vụ chỉ nhặt một lần; gọi sai thứ tự hiện nhiệm vụ cần làm và không chuyển bước. Có thể hủy bàn phím bằng ESC và mở lại, mã nhập sẽ được xóa. Tham số Door Code mặc định 1745; nếu đổi mã cần sửa nội dung manh mối trong A10QuestManager cho khớp.

Đã kiểm tra biên dịch các script mới cùng script hiện tại với bộ thư viện Unity của dự án. Chưa xác nhận Play Mode, kích thước model sau import, vị trí đồ vật trong map hoặc hình thức giao diện ở các độ phân giải. Lần thử tạo prefab bằng Unity chạy nền chưa sinh prefab hay nhật ký, nên chưa tính là kiểm chứng Unity thành công.

Khi nghiệm thu, thử: tương tác công tắc trước cầu chì; bấm bàn phím trước khi có điện; nhập sai rồi đúng mã; đến EXIT trước khi có thẻ; nhặt lại vật đã lấy; hết giờ khi đang đọc hoặc nhập mã; Pause/Resume; đi trọn chuỗi đến thành công. Kết quả mong đợi là không bỏ qua bước và không thao tác được sau khi hết giờ.

