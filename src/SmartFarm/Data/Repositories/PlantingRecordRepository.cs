using System;
using System.Collections.Generic;
using System.Data;
using Npgsql;
using SmartFarm.Data;
using SmartFarm.Features.Planting.Models;

namespace SmartFarm.Data.Repositories;

public class PlantingRecordRepository
{
    private NpgsqlConnection CreateConnection()
    {
        return DbConnection.CreateConnection();
    }

    // Đọc tất cả các giá trị nhãn hợp lệ của ENUM season_status trực tiếp từ DB
    public List<string> GetSeasonStatusEnumValues()
    {
        var list = new List<string>();
        try
        {
            const string q = "SELECT enumlabel FROM pg_enum WHERE enumtypid = 'season_status'::regtype ORDER BY enumsortorder;";
            using var conn = CreateConnection();
            conn.Open();
            using var cmd = new NpgsqlCommand(q, conn);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(reader.GetString(0));
            }
        }
        catch { }
        return list;
    }

    // Hàm chuyển đổi từ chữ tiếng Anh trong CSDL sang tiếng Việt để hiển thị lên bảng
    public static string MapStatusToDisplay(string? dbStatus)
    {
        return (dbStatus?.Trim()) switch
        {
            "Growing" => "Đang diễn ra",
            "Ended" => "Đã kết thúc",
            "Resting" => "Đang nghỉ",
            _ => dbStatus ?? "Đang diễn ra"
        };
    }
    public List<PlantingRecord> GetAll()
    {
        var list = new List<PlantingRecord>();

        // Dùng m."TrangThai"::text để không bao giờ bị lỗi chuyển đổi enum khi đọc
        const string query = @"
            SELECT m.""MuaVuID"", m.""NhaKinhID"", COALESCE(nk.""TenNhaKinh"", 'Chưa gán') AS ""TenNhaKinh"",
                   m.""CayTrongID"", COALESCE(ct.""TenCay"", 'Chưa gán') AS ""TenCay"",
                   m.""NgayBatDau"", m.""NgayKetThuc"", m.""LyDoKetThuc"", m.""GiaBanTrungBinh"", 
                   COALESCE(m.""TrangThai""::text, '') AS ""TrangThai"",
                   m.""DonViSanLuong""
            FROM ""MuaVu"" m
            LEFT JOIN ""NhaKinh"" nk ON m.""NhaKinhID"" = nk.""NhaKinhID""
            LEFT JOIN ""CayTrong"" ct ON m.""CayTrongID"" = ct.""CayTrongID""
            ORDER BY m.""MuaVuID"" DESC";

        using var conn = CreateConnection();
        conn.Open();
        using var cmd = new NpgsqlCommand(query, conn);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new PlantingRecord
            {
                MuaVuID = reader.GetInt32(reader.GetOrdinal("MuaVuID")),
                NhaKinhID = reader.GetInt32(reader.GetOrdinal("NhaKinhID")),
                TenNhaKinh = reader.GetString(reader.GetOrdinal("TenNhaKinh")),
                CayTrongID = reader.GetInt32(reader.GetOrdinal("CayTrongID")),
                TenCay = reader.GetString(reader.GetOrdinal("TenCay")),
                NgayBatDau = reader.GetDateTime(reader.GetOrdinal("NgayBatDau")),
                NgayKetThuc = reader.IsDBNull(reader.GetOrdinal("NgayKetThuc")) ? null : reader.GetDateTime(reader.GetOrdinal("NgayKetThuc")),
                LyDoKetThuc = reader.IsDBNull(reader.GetOrdinal("LyDoKetThuc")) ? null : reader.GetString(reader.GetOrdinal("LyDoKetThuc")),
                GiaBanTrungBinh = reader.IsDBNull(reader.GetOrdinal("GiaBanTrungBinh")) ? null : reader.GetDecimal(reader.GetOrdinal("GiaBanTrungBinh")),
                TrangThai = MapStatusToDisplay(reader.IsDBNull(reader.GetOrdinal("TrangThai")) ? "" : reader.GetString(reader.GetOrdinal("TrangThai"))),
                DonViSanLuong = reader.IsDBNull(reader.GetOrdinal("DonViSanLuong")) ? null : reader.GetString(reader.GetOrdinal("DonViSanLuong"))
            });
        }
        return list;
    }

    public bool Insert(PlantingRecord record)
    {
        const string query = @"
            INSERT INTO ""MuaVu"" (""NhaKinhID"", ""CayTrongID"", ""NgayBatDau"", ""NgayKetThuc"", ""LyDoKetThuc"", ""GiaBanTrungBinh"", ""TrangThai"", ""DonViSanLuong"")
            VALUES (@NhaKinhID, @CayTrongID, @NgayBatDau, @NgayKetThuc, @LyDoKetThuc, @GiaBanTrungBinh, @TrangThai::season_status, @DonViSanLuong)";

        using var conn = CreateConnection();
        conn.Open();

        using var cmd = new NpgsqlCommand(query, conn);
        cmd.Parameters.AddWithValue("@NhaKinhID", record.NhaKinhID);
        cmd.Parameters.AddWithValue("@CayTrongID", record.CayTrongID);
        cmd.Parameters.AddWithValue("@NgayBatDau", record.NgayBatDau);

        // Đảm bảo truyền DBNull tuyệt đối nếu không có giá trị
        cmd.Parameters.AddWithValue("@NgayKetThuc", record.NgayKetThuc.HasValue ? (object)record.NgayKetThuc.Value : DBNull.Value);

        object reasonVal = string.IsNullOrWhiteSpace(record.LyDoKetThuc) ? DBNull.Value : record.LyDoKetThuc.Trim();
        cmd.Parameters.AddWithValue("@LyDoKetThuc", reasonVal);

        cmd.Parameters.AddWithValue("@GiaBanTrungBinh", (object?)record.GiaBanTrungBinh ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@TrangThai", record.TrangThai);

        object unitVal = string.IsNullOrWhiteSpace(record.DonViSanLuong) ? DBNull.Value : record.DonViSanLuong.Trim();
        cmd.Parameters.AddWithValue("@DonViSanLuong", unitVal);

        return cmd.ExecuteNonQuery() > 0;
    }

    public bool Update(PlantingRecord record)
    {
        const string query = @"
            UPDATE ""MuaVu""
            SET ""NhaKinhID"" = @NhaKinhID, 
                ""CayTrongID"" = @CayTrongID, 
                ""NgayBatDau"" = @NgayBatDau, 
                ""NgayKetThuc"" = @NgayKetThuc, 
                ""LyDoKetThuc"" = @LyDoKetThuc, 
                ""GiaBanTrungBinh"" = @GiaBanTrungBinh, 
                ""TrangThai"" = @TrangThai::season_status,
                ""DonViSanLuong"" = @DonViSanLuong
            WHERE ""MuaVuID"" = @MuaVuID";

        using var conn = CreateConnection();
        conn.Open();

        using var cmd = new NpgsqlCommand(query, conn);
        cmd.Parameters.AddWithValue("@MuaVuID", record.MuaVuID);
        cmd.Parameters.AddWithValue("@NhaKinhID", record.NhaKinhID);
        cmd.Parameters.AddWithValue("@CayTrongID", record.CayTrongID);
        cmd.Parameters.AddWithValue("@NgayBatDau", record.NgayBatDau);

        // Kiểm tra chặt chẽ: nếu trạng thái là Growing thì luôn ép về DBNull
        bool isGrowing = record.TrangThai.Equals("Growing", StringComparison.OrdinalIgnoreCase);

        if (isGrowing || !record.NgayKetThuc.HasValue)
        {
            cmd.Parameters.AddWithValue("@NgayKetThuc", DBNull.Value);
            cmd.Parameters.AddWithValue("@LyDoKetThuc", DBNull.Value);
        }
        else
        {
            cmd.Parameters.AddWithValue("@NgayKetThuc", record.NgayKetThuc.Value);
            cmd.Parameters.AddWithValue("@LyDoKetThuc", string.IsNullOrWhiteSpace(record.LyDoKetThuc) ? DBNull.Value : record.LyDoKetThuc.Trim());
        }

        cmd.Parameters.AddWithValue("@GiaBanTrungBinh", (object?)record.GiaBanTrungBinh ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@TrangThai", record.TrangThai);

        object unitVal = string.IsNullOrWhiteSpace(record.DonViSanLuong) ? DBNull.Value : record.DonViSanLuong.Trim();
        cmd.Parameters.AddWithValue("@DonViSanLuong", unitVal);

        return cmd.ExecuteNonQuery() > 0;
    }

    public DataTable GetGardensLookup()
    {
        var dt = new DataTable();
        using var conn = CreateConnection();
        using var da = new NpgsqlDataAdapter(@"SELECT ""NhaKinhID"", ""TenNhaKinh"" FROM ""NhaKinh"" ORDER BY ""TenNhaKinh""", conn);
        da.Fill(dt);
        return dt;
    }

    public DataTable GetPlantsLookup()
    {
        var dt = new DataTable();
        using var conn = CreateConnection();
        using var da = new NpgsqlDataAdapter(@"SELECT ""CayTrongID"", ""TenCay"" FROM ""CayTrong"" ORDER BY ""TenCay""", conn);
        da.Fill(dt);
        return dt;
    }
}