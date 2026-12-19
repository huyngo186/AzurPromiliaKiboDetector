# Phase 1 — Game Data Reconnaissance

**Ngày khảo sát lại:** 2026-12-11 (Asia/Saigon)  
**MVP hiện tại:** Phát hiện special Kibo, ID nếu có, tọa độ X/Y/Z, trạng thái xuất hiện/biến mất và cập nhật runtime. Phân loại Off-color/Starlight/Shiny đã được bỏ khỏi phạm vi.  
**Ranh giới còn hiệu lực:** Không bypass anti-cheat/cơ chế bảo vệ; không packet interception. Không cài hay nạp mod trong lần khảo sát này.

## Kết luận

Tài liệu và source công khai của [AzurLua-KIBO](https://github.com/ZhuiLanMin/AzurLua-KIBO) chứng minh có một mẫu triển khai thu thập ID và tọa độ X/Y/Z cho **special Kibo được game đưa vào bảng tips**: mod dùng AzurLua/IL2CPP reflection để đọc `m_MainScreenTipsTargets`, lấy `WorldMapId` và `RefreshPosition`, rồi ghi `targets.txt`. Source mô tả lấy mẫu khoảng 4 lần liên tiếp (xấp xỉ 1 giây) để bỏ tip thoáng qua.

Đây là **Verified từ source/docs công khai**, chưa phải xác minh trên cài đặt hiện tại. Chưa thấy AzurLua hoặc thư mục state của mod trong các vị trí phổ biến đã kiểm tra; chưa chạy thử mod. Tọa độ là tọa độ của tip/điểm refresh trong dữ liệu đó, không phải bằng chứng rằng đã lấy transform trực tiếp của mọi cá thể Kibo đang tồn tại. Phạm vi MVP hiện tại không còn yêu cầu phân loại biến thể.

| Câu hỏi MVP | Kết quả |
|---|---|
| Nhận diện mục tiêu Kibo | **Partially verified:** repo ánh xạ mục tiêu tip sang `WorldMapId`; chưa xác minh trên máy này và không bao gồm mọi Kibo thường. |
| Lấy X/Y/Z | **Partially verified:** source đọc `RefreshPosition.x/y/z` và hợp đồng ghi `id,x,y,z`; chưa kiểm chứng độ chính xác thực tế trên build cục bộ. |
| Cập nhật khi game chạy | **Verified từ source/docs, chưa chạy tại máy:** source lấy mẫu định kỳ và ghi state khi nội dung đổi; contract cảnh báo timestamp file chỉ đổi khi nội dung file đổi, nên heartbeat mới là tín hiệu mod đang sống. |
| Phạm vi vùng/map | **Partially verified:** dữ liệu gắn `sceneId/map`; source nói tọa độ tip không phụ thuộc việc unit có nằm trong AOI. Chưa chứng minh tips luôn chứa toàn bộ mục tiêu trên toàn map hoặc mọi Kibo. |

## Khảo sát máy cục bộ

### Game và tiến trình

- Game nằm tại `D:\games\YostarGames\AZUPRO_JP`; launcher tại `D:\games\YostarGames\AZUPRO_JP_Gamelauncher`.
- Lúc khảo sát lại, tiến trình `AzurPromiliaJP` đang chạy (PID 11436). Windows không trả executable path/command line qua truy vấn tiến trình đã dùng.
- Thư mục cài đặt có `AzurPromiliaJP.exe`, `GameAssembly.dll`, `UnityPlayer.dll`, `AzurPromiliaJP_Data`, `PersistentDataPath`, `CrashSightLog` và `AntiCheatExpert`.
- game-launcher-config.json báo version 1.0.2; executable báo Unity 2022.3.62f3. Chưa có build identifier cục bộ đủ để đối chiếu chính xác với commit/release mod.
- Kiểm tra tên thư mục trực tiếp ở `D:\games`, `D:\apps`, `%LOCALAPPDATA%`, `%APPDATA%` và hai thư mục Program Files không thấy thư mục `AzurLua`. Đây là tìm kiếm hẹp theo vị trí phổ biến, không phải chứng minh loader không được cài ở nơi khác.

### Log và state cục bộ

- `PersistentDataPath\Log` có các log game ngày 2026-12-10 và 2026-12-11. Tại thời điểm kiểm tra, log mới nhất `MJLog_2026_1211_1405_57.log` dài 0 byte; các log trước đó trong ngày có nội dung.
- Tìm trong bốn log mới nhất không thấy các tên implementation `m_MainScreenTipsTargets`, `RefreshPosition`, `WorldMapId`, `targets.txt` hoặc `SpecialMonsterHudManager`. Có một số kết quả chung cho `キボ`, `tips`, `entityId` và `Kibo`; chúng không tạo thành bản ghi mục tiêu ID+XYZ.
- Không tìm thấy state directory `kibo.hudrange` trong các vị trí phổ biến đã khảo sát. Vì vậy chưa có output thực tế của mod trên máy để đối chiếu.
- Không đọc bộ nhớ, không attach debugger, không cài mod, không sửa file game hoặc thay đổi trạng thái game trong khảo sát này.

### Asset cục bộ

- Thư mục Unity `AzurPromiliaJP_Data` và các asset đóng gói hiện diện. `StreamingAssets` chủ yếu có file `.r` tên dạng hash cùng các định dạng khác.
- Lần khảo sát này không giải mã hoặc phân tích sâu asset; chưa có bằng chứng asset tĩnh nào cung cấp snapshot special Kibo runtime.

## Phương pháp của AzurLua-KIBO theo source công khai

1. README mô tả Lua mod được nạp bởi AzurLua; luồng dữ liệu là game → IL2CPP reflection trong mod → file state cục bộ → GUI/map server đọc file. [README](https://github.com/ZhuiLanMin/AzurLua-KIBO/blob/main/README.md)
2. `main.lua` ghi rõ `m_MainScreenTipsTargets` là dictionary `Int32 -> MainScreenTipsTarget`; code liệt kê `Values`, đọc `WorldMapId`, `RefreshPosition` và các thành phần `x/y/z`. Source giải thích dùng tip values thay cho `m_AllWorldMapUnits` vì bảng unit phụ thuộc AOI, trong khi tip có thể có tọa độ dù unit không được load. [Source: scan_special](https://github.com/ZhuiLanMin/AzurLua-KIBO/blob/main/kibo.hudrange-0.5.29/main.lua#L765-L835)
3. Source ghi mục tiêu ra `targets.txt` theo dạng `id,x,y,z`, giữ thêm `acct` và `map`; chỉ ghi lại khi nội dung hoặc metadata thay đổi. [Source: write_targets](https://github.com/ZhuiLanMin/AzurLua-KIBO/blob/main/kibo.hudrange-0.5.29/main.lua#L2285-L2300)
4. Source lấy mẫu tips mỗi khoảng 0,25 giây và yêu cầu 4 mẫu liên tiếp để lọc tip 1–2 frame có thể đại diện slot spawn thất bại. Đây là cách lọc do repo mô tả, chưa được kiểm chứng độc lập trên máy này. [Source: filter_tips_ghost](https://github.com/ZhuiLanMin/AzurLua-KIBO/blob/main/kibo.hudrange-0.5.29/main.lua#L2236-L2283)
5. Source cảnh báo `RefreshPosition` có thể là điểm refresh cấu hình trước khi entity sinh ra; nếu spawn thất bại, tip có thể biến mất sau 1–2 frame. Do đó tọa độ cần được hiểu là vị trí của tip/refresh point, không mặc định là vị trí transform hiện thời của cá thể. Repo xử lý một phần bằng lọc liên tiếp. [Source: ghost-tip notes](https://github.com/ZhuiLanMin/AzurLua-KIBO/blob/main/kibo.hudrange-0.5.29/main.lua#L2236-L2245)
6. Repo có thêm chức năng mở rộng AOI tạm thời cho quét trứng toàn bản đồ; đó là chức năng riêng, không cần thiết để đọc special Kibo từ tip table. Repo mô tả tự lưu/khôi phục các tham số đã đổi; vẫn là một phương thức mod có tác động trong tiến trình. [README](https://github.com/ZhuiLanMin/AzurLua-KIBO)

## Tương thích và giới hạn bằng chứng

- Trang README và cây repo vẫn nêu thư mục `kibo.hudrange-0.5.29`, trong khi `main.lua` khai báo `VER='1.0.4'`, contract đầu repo nói mod 1.0.4/contract 2.6, còn README chứa một số chỉ dấu contract/test cũ hơn. Đây là dấu hiệu tài liệu/đóng gói không đồng nhất; cần khóa vào một commit hoặc release cụ thể trước khi dựa vào schema.
- README nói cần AzurLua loader, yêu cầu tương thích game/mod loader không được bảo đảm và cảnh báo reflection/thay đổi bộ nhớ có thể vi phạm điều khoản game. [README, cảnh báo](https://github.com/ZhuiLanMin/AzurLua-KIBO/blob/main/README.md#disclaimer)
- Hợp đồng `targets.txt` cho biết snapshot ghi `id,x,y,z`, với X/Z là mặt phẳng thế giới và Y là độ cao. File chỉ gồm các special Kibo mà tip system cung cấp; không phải danh sách mọi entity trong scene. [Contract, targets.txt](https://github.com/ZhuiLanMin/AzurLua-KIBO/blob/main/docs/CONTRACT.md)
- Source công khai xác nhận mod cố đọc theo chu kỳ, nhưng chưa chứng minh tần suất/độ trễ thực tế với build đang cài, độ chính xác vị trí, hoặc độ bao phủ theo vùng của phiên bản hiện tại.

## Trạng thái bằng chứng

### Verified

- Game JP và launcher hiện diện trên ổ D; tiến trình game chạy trong khảo sát lại.
- Repo công khai có source thực hiện truy cập tip manager, đọc ID và `RefreshPosition`, lọc các mục tiêu thoáng qua và xuất ID+XYZ ra file.
- Contract công khai quy định định dạng `targets.txt` và metadata map/account.

### Hypothesis cần kiểm chứng

- Cài đúng phiên bản AzurLua/mod và chạy trên build cục bộ sẽ tạo `targets.txt` tương thích với contract công khai.
- Các `RefreshPosition` còn lại sau lọc tương ứng đủ chính xác với điểm Kibo cần người chơi tới; cần đối chiếu với UI/thực địa.
- Danh sách tips bao phủ đúng tập special Kibo mà MVP muốn theo dõi trên scene hiện hành.

### Unknown

- AzurLua đã được cài ở vị trí khác hay chưa và mod có khởi chạy trên game hiện tại không.
- Phiên bản/release cụ thể nào của mod tương thích với build game trên máy.
- Độ chính xác và ngữ nghĩa thực tế của `RefreshPosition` qua kiểm chứng trong game.
- Độ trễ phát hiện, sự kiện spawn/despawn và giới hạn theo scene/AOI của tips.
- Tính tương thích với cơ chế bảo vệ và quy định hiện hành của nhà phát hành.

## Bước tiếp theo đề xuất

1. Chốt một commit/release tương thích; đối chiếu README, `main.lua`, contract và manifest build vì các nhãn phiên bản công khai chưa thống nhất.
2. Chỉ khi đã cài đặt/cho phép loader phù hợp, kiểm tra state output của mod mà không bật chức năng quét trứng/AOI; xác nhận `heartbeat.txt`, metadata `map/account` và `targets.txt`.
3. Đối chiếu một vài điểm tip hiển thị với vị trí Kibo trong game để xác minh `RefreshPosition` là tọa độ dùng được; ghi rõ sai số và trường hợp tip ma.
4. Sau khi source ID+XYZ được xác nhận trên máy, mới làm consumer CLI tối thiểu đọc state file; kiểm tra kết nối qua heartbeat và phát hiện thay đổi snapshot.

