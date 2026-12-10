using Dapper;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.DTOs;

namespace RestaurantAPI.DAO.Implement
{
    public class ChatRepository(DbSession session) : IChatRepository
    {
        public async Task<List<ChatContactDto>> GetChatContactsAsync(int currentStaffId)
        {
            string sql = @"
                SELECT
                    nv.NhanVienID,
                    nv.MaNV,
                    nv.HoTen,
                    nv.VaiTro,
                    ISNULL((
                        SELECT COUNT(*)
                        FROM TINNHAN tn
                        WHERE tn.NguoiGuiID = nv.NhanVienID
                          AND tn.NguoiNhanID = @CurrentStaffId
                          AND tn.DaDoc = 0
                    ), 0) AS UnreadCount
                FROM NHANVIEN nv
                LEFT JOIN TAIKHOAN tk ON tk.NhanVienID = nv.NhanVienID
                WHERE nv.NhanVienID <> @CurrentStaffId
                  AND (tk.TrangThai IS NULL OR tk.TrangThai <> N'Bị khóa')
                ORDER BY UnreadCount DESC, nv.HoTen ASC;";

            var rows = await session.Connect.QueryAsync<ChatContactDto>(
                sql, new { CurrentStaffId = currentStaffId }, session.Transaction);
            return rows.ToList();
        }

        public async Task<bool> StaffExistsAsync(int staffId)
        {
            return await session.Connect.ExecuteScalarAsync<int>(
                "SELECT COUNT(1) FROM NHANVIEN WHERE NhanVienID = @StaffId",
                new { StaffId = staffId },
                session.Transaction) > 0;
        }

        public async Task<List<ChatMessageDto>> GetConversationAsync(int currentStaffId, int peerStaffId)
        {
            string sql = @"
                SELECT
                    tn.TinNhanID,
                    tn.NguoiGuiID,
                    nv.HoTen AS TenNguoiGui,
                    nv.VaiTro AS VaiTroNguoiGui,
                    tn.NguoiNhanID,
                    tn.NoiDung,
                    tn.ThoiGianGui,
                    tn.DaDoc
                FROM TINNHAN tn
                JOIN NHANVIEN nv ON tn.NguoiGuiID = nv.NhanVienID
                WHERE (tn.NguoiGuiID = @CurrentStaffId AND tn.NguoiNhanID = @PeerStaffId)
                   OR (tn.NguoiGuiID = @PeerStaffId AND tn.NguoiNhanID = @CurrentStaffId)
                ORDER BY tn.ThoiGianGui ASC, tn.TinNhanID ASC;";

            var rows = await session.Connect.QueryAsync<ChatMessageDto>(
                sql,
                new { CurrentStaffId = currentStaffId, PeerStaffId = peerStaffId },
                session.Transaction);
            return rows.ToList();
        }

        public async Task MarkAsReadAsync(int currentStaffId, int peerStaffId)
        {
            string sql = @"
                UPDATE TINNHAN
                SET DaDoc = 1
                WHERE NguoiGuiID = @PeerStaffId
                  AND NguoiNhanID = @CurrentStaffId
                  AND DaDoc = 0;";

            await session.Connect.ExecuteAsync(
                sql,
                new { CurrentStaffId = currentStaffId, PeerStaffId = peerStaffId },
                session.Transaction);
        }

        public async Task<ChatMessageDto?> InsertMessageAsync(int senderId, int receiverId, string content)
        {
            string sql = @"
                INSERT INTO TINNHAN (NguoiGuiID, NguoiNhanID, NoiDung, ThoiGianGui, DaDoc)
                VALUES (@SenderId, @ReceiverId, @Content, GETDATE(), 0);

                DECLARE @NewId int = CAST(SCOPE_IDENTITY() AS int);

                SELECT
                    tn.TinNhanID,
                    tn.NguoiGuiID,
                    nv.HoTen AS TenNguoiGui,
                    nv.VaiTro AS VaiTroNguoiGui,
                    tn.NguoiNhanID,
                    tn.NoiDung,
                    tn.ThoiGianGui,
                    tn.DaDoc
                FROM TINNHAN tn
                JOIN NHANVIEN nv ON tn.NguoiGuiID = nv.NhanVienID
                WHERE tn.TinNhanID = @NewId;";

            return await session.Connect.QueryFirstOrDefaultAsync<ChatMessageDto>(
                sql,
                new { SenderId = senderId, ReceiverId = receiverId, Content = content },
                session.Transaction);
        }
    }
}
