-- 01_CreateTables.sql
-- Script khởi tạo phần dữ liệu người dùng theo ERD SmartFarm.
-- Chạy trên PostgreSQL/Supabase. Script không tự chạy trong ứng dụng.

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_type
        WHERE typname = 'vai_tro'
          AND typnamespace = 'public'::regnamespace
    ) THEN
        CREATE TYPE public.vai_tro AS ENUM ('Admin', 'Technician');
    END IF;
END $$;

CREATE TABLE IF NOT EXISTS public."NguoiDung" (
    "NguoiDungID" integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    "HoTen" varchar(100) NOT NULL,
    "TenDangNhap" varchar(50) NOT NULL,
    "MatKhauHash" varchar(512) NOT NULL,
    "Email" varchar(254) NOT NULL,
    "VaiTro" public.vai_tro NOT NULL,
    "NhaKinhID" integer NULL,
    "TrangThai" boolean NOT NULL DEFAULT TRUE
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_nguoidung_tendangnhap
    ON public."NguoiDung" (LOWER("TenDangNhap"));

CREATE UNIQUE INDEX IF NOT EXISTS ux_nguoidung_email
    ON public."NguoiDung" (LOWER("Email"));
