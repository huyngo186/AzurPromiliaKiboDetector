# Azur Promilia Kibo Detector

## 1. Project Overview

Azur Promilia Kibo Detector là công cụ CLI dành cho Windows PC, có mục tiêu phát hiện các Kibo đặc biệt trong game Azur Promilia JP.

Công cụ đọc dữ liệu có thể truy cập hợp lệ từ game đang chạy, xác định Kibo đặc biệt và hiển thị tọa độ để người chơi tự tìm và bắt trong game.

Mục tiêu đầu tiên là chứng minh khả năng đọc và nhận diện dữ liệu thực tế, không phải xây dựng một ứng dụng hoàn chỉnh ngay từ đầu.

## 2. MVP Requirements

### 2.1. Target Scope

Phát hiện các Kibo đặc biệt mà nguồn dữ liệu runtime xác định được. MVP không phân loại biến thể màu hoặc độ hiếm.

### 2.2. Detection

- Phát hiện Kibo đang tồn tại trong dữ liệu runtime có thể truy cập.
- Lấy thông tin định danh entity nếu có.
- Lấy tọa độ X, Y, Z nếu dữ liệu hỗ trợ.
- Theo dõi trạng thái xuất hiện và biến mất.
- Cập nhật kết quả liên tục khi game đang chạy.

### 2.3 Optional Map View

- Show detected Kibo as markers on a 2D local map when matching scene projection metadata and a local map image are available.
- Use the current scene ID to select the map; do not infer a region from coordinates alone.
- Project world X/Z to map pixels and show Y as elevation.
- If map metadata or image is missing, explain what is missing instead of drawing a guessed location.

### 2.4. CLI Output

Thông tin cần hiển thị:

- Game connection status.
- Entity ID hoặc tên nếu có.
- World coordinates: X, Y, Z.
- Last detected time.

Ví dụ minh họa:

```text

Azur Promilia Kibo Detector

Game Status: Connected

Detected Kibo: 2

\[1] Kibo

&#x20;   Entity ID: example\_001

&#x20;   Position: X=125.4, Y=0.0, Z=382.7

\[2] Kibo

&#x20;   Entity ID: example\_002

&#x20;   Position: X=410.2, Y=12.5, Z=96.8

Last Update: 22:30:15

```

Các giá trị trên chỉ minh họa định dạng đầu ra, không phải dữ liệu thực tế của game.

## 3. Constraints

- Game: Azur Promilia JP.
- Platform: Windows PC.
- Game installation: Drive D:.
- Interface: CLI / Terminal.
- Detection scope: Các special-Kibo target được tip manager cung cấp cho scene hiện tại; không cam kết liệt kê mọi Kibo/entity trong AOI.
- Không yêu cầu desktop GUI trong MVP; bản đồ là trang local tùy chọn.
- Không bypass anti-cheat hoặc cơ chế bảo vệ.
- Có thể khảo sát phương pháp mod/runtime integration, bao gồm injection hoặc thay đổi trạng thái game, nếu không bypass anti-cheat hoặc cơ chế bảo vệ.
- Không triển khai packet interception.

Nếu không thể truy cập dữ liệu cần thiết bằng phương pháp phù hợp, cần ghi nhận giới hạn và báo cáo.

## 4. Development Workflow

### Phase 1 — Game Data Reconnaissance

Khảo sát game files, logs và các nguồn dữ liệu runtime có thể truy cập hợp lệ.

Mục tiêu cần xác minh:

1\. Có thể xác định entity Kibo không?

2\. Có thể lấy tọa độ X, Y, Z không?

3\. Có thể theo dõi dữ liệu khi game đang chạy không?

4\. Dữ liệu có giới hạn theo khu vực đang load không?

Kết quả lưu tại:

`docs/RECONNAISSANCE.md`

### Phase 2 — Detection PoC

Chỉ thực hiện khi Phase 1 chứng minh được nguồn dữ liệu phù hợp.

Xây dựng một PoC tối thiểu để xác minh khả năng phát hiện Kibo và lấy tọa độ.

### Phase 3 — CLI MVP

Xây dựng CLI hoàn chỉnh dựa trên kết quả PoC.

### Phase 4 — Validation

Đối chiếu kết quả Detector với vị trí Kibo thực tế trong game.

Đánh giá độ chính xác và giới hạn phát hiện.

---

## Documentation Rules

Các tài liệu kỹ thuật chi tiết chỉ được tạo khi có kết quả khảo sát thực tế.

Không tự tạo dữ liệu giả để lấp đầy những thông tin chưa xác định.

Mọi kết luận cần phân biệt rõ:

- Verified: Đã xác minh.
- Hypothesis: Giả thuyết cần kiểm chứng.
- Unknown: Chưa xác định được.

Ưu tiên tính chính xác và bằng chứng thực tế hơn tốc độ triển khai.
