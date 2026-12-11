# Giao diện kinh dị cho Lời Nguyền Tòa A10

Thiết kế lấy định hướng từ ảnh tham chiếu người dùng gửi: nền đen than với nhiễu nhẹ, viền xám bạc có góc cắt, chữ trắng ngà và điểm nhấn đỏ sẫm. Áp dụng cho giao diện đang có trong game; không sao chép hình nền hoặc logo của ảnh mẫu.

- Nhiệm vụ nằm trong khung nhỏ góc trái; đồng hồ tách thành khung góc phải. Trong hai phút cuối, số và viền đồng hồ chuyển đỏ.
- Thông báo xuất hiện ở dưới màn hình; lời nhắc tương tác có ô phím E riêng, dùng mô tả hành động thay cho tên model và số thứ tự trong Hierarchy.
- Ghi chú và bàn phím dùng khung giữa màn hình, nền phía sau tối lại. Nút có viền bạc, đổi đỏ khi trỏ chuột; nút xác nhận mở khóa dùng đỏ sẫm.
- Ghi chú cũ dùng NoteUI cũng nhận giao diện mới và hỗ trợ cuộn nội dung dài. Các prompt World Space cũ được ẩn để không trùng lời nhắc mới.
- Kết thúc thành công/thất bại có khung thông báo riêng cùng phong cách.

HorrorUI là bộ vẽ chung. UI co theo không gian thiết kế tối thiểu 1280 x 720; ở tỉ lệ màn hình rộng hơn, khung trái/phải và hộp giữa vẫn bám đúng vị trí tương ứng. Mã không tạo Canvas hoặc yêu cầu gán lại scene. Chữ tiêu đề ưu tiên Georgia/Times New Roman, chữ nội dung dùng font giao diện Unity để giữ khả năng đọc tiếng Việt.

Đã kiểm tra biên dịch. Chưa xác nhận hình ảnh trong Game View hoặc Play Mode; cần kiểm tra font tiếng Việt, độ tương phản, các nút và nội dung dài trên máy chạy game. Các tài nguyên và cơ chế nhiệm vụ vẫn sử dụng liên kết scene hiện có.
