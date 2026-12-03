-- Auth table from the database specification. The application never runs schema changes automatically.
CREATE TABLE IF NOT EXISTS public.nguoi_dung (
    ma_nguoi_dung bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    ten_dang_nhap varchar(50) NOT NULL,
    mat_khau_hash varchar(255) NOT NULL,
    ho_va_ten varchar(100) NOT NULL,
    ma_nha_kinh bigint NULL,
    email varchar(255) NOT NULL,
    vai_tro varchar(30) NOT NULL
        CHECK (vai_tro IN ('admin', 'quan_ly', 'ky_thuat_vien', 'nhan_vien')),
    so_dien_thoai varchar(20) NULL,
    trang_thai varchar(20) NOT NULL DEFAULT 'hoat_dong'
        CHECK (trang_thai IN ('hoat_dong', 'tam_khoa', 'vo_hieu_hoa'))
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_nguoi_dung_ten_dang_nhap
    ON public.nguoi_dung (LOWER(ten_dang_nhap));

CREATE UNIQUE INDEX IF NOT EXISTS ux_nguoi_dung_email
    ON public.nguoi_dung (LOWER(email));
