-- Allow technician accounts to be created before greenhouse assignment.
-- Login remains blocked in AuthService until ma_nha_kinh is assigned.
BEGIN;

ALTER TABLE public.nguoi_dung
    DROP CONSTRAINT IF EXISTS ck_nguoi_dung_ky_thuat_vien_nha_kinh;

ALTER TABLE public.nguoi_dung
    ALTER COLUMN ma_nha_kinh DROP NOT NULL;

COMMIT;

-- Verification: this query should return no rows.
SELECT conname
FROM pg_constraint
WHERE conrelid = 'public.nguoi_dung'::regclass
  AND conname = 'ck_nguoi_dung_ky_thuat_vien_nha_kinh';

-- Verification: ma_nha_kinh should report is_nullable = 'YES'.
SELECT column_name, is_nullable
FROM information_schema.columns
WHERE table_schema = 'public'
  AND table_name = 'nguoi_dung'
  AND column_name = 'ma_nha_kinh';
