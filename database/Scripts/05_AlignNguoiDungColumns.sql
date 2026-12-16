-- Align existing auth-column names with the database specification.
-- Renaming preserves the existing values and updates dependent indexes/constraints.
DO $$
DECLARE
    old_column_exists boolean;
    new_column_exists boolean;
BEGIN
    IF to_regclass('public.nguoi_dung') IS NULL THEN
        RAISE EXCEPTION 'Required table public.nguoi_dung does not exist';
    END IF;

    SELECT EXISTS (
        SELECT 1
        FROM information_schema.columns
        WHERE table_schema = 'public'
          AND table_name = 'nguoi_dung'
          AND column_name = 'mat_khau_ma_hoa'
    ) INTO old_column_exists;
    SELECT EXISTS (
        SELECT 1
        FROM information_schema.columns
        WHERE table_schema = 'public'
          AND table_name = 'nguoi_dung'
          AND column_name = 'mat_khau_hash'
    ) INTO new_column_exists;

    IF old_column_exists AND NOT new_column_exists THEN
        ALTER TABLE public.nguoi_dung RENAME COLUMN mat_khau_ma_hoa TO mat_khau_hash;
    ELSIF old_column_exists AND new_column_exists THEN
        RAISE EXCEPTION 'Both mat_khau_ma_hoa and mat_khau_hash exist; resolve the duplicate columns manually';
    ELSIF NOT new_column_exists THEN
        RAISE EXCEPTION 'Neither mat_khau_ma_hoa nor mat_khau_hash exists';
    END IF;

    SELECT EXISTS (
        SELECT 1
        FROM information_schema.columns
        WHERE table_schema = 'public'
          AND table_name = 'nguoi_dung'
          AND column_name = 'ho_ten'
    ) INTO old_column_exists;
    SELECT EXISTS (
        SELECT 1
        FROM information_schema.columns
        WHERE table_schema = 'public'
          AND table_name = 'nguoi_dung'
          AND column_name = 'ho_va_ten'
    ) INTO new_column_exists;

    IF old_column_exists AND NOT new_column_exists THEN
        ALTER TABLE public.nguoi_dung RENAME COLUMN ho_ten TO ho_va_ten;
    ELSIF old_column_exists AND new_column_exists THEN
        RAISE EXCEPTION 'Both ho_ten and ho_va_ten exist; resolve the duplicate columns manually';
    ELSIF NOT new_column_exists THEN
        RAISE EXCEPTION 'Neither ho_ten nor ho_va_ten exists';
    END IF;
END
$$;
