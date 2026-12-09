CREATE TABLE IF NOT EXISTS branches (
  id            bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  code          int  NOT NULL UNIQUE CHECK (code BETWEEN 1 AND 999),
  name          text NOT NULL UNIQUE,
  last_receipt  int  NOT NULL DEFAULT 0 CHECK (last_receipt BETWEEN 0 AND 9999999)
);

CREATE TABLE IF NOT EXISTS programs (
  id    bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  name  text NOT NULL UNIQUE
);

CREATE TABLE IF NOT EXISTS courses (
  id          bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  program_id  bigint NOT NULL REFERENCES programs(id),
  name        text   NOT NULL,
  fee         bigint NOT NULL CHECK (fee >= 0),
  UNIQUE (program_id, name)
);

CREATE TABLE IF NOT EXISTS students (
  id                bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  branch_id         bigint NOT NULL REFERENCES branches(id),
  program_id        bigint NOT NULL REFERENCES programs(id),
  name              text   NOT NULL,
  mobile            text   NOT NULL,
  discount_percent  numeric(5,2) NOT NULL CHECK (discount_percent BETWEEN 0 AND 100),
  total_fee         bigint NOT NULL CHECK (total_fee >= 0),
  discount_amount   bigint NOT NULL CHECK (discount_amount BETWEEN 0 AND total_fee),
  payable           bigint NOT NULL CHECK (payable = total_fee - discount_amount),
  created_at        timestamptz NOT NULL DEFAULT now()
);

-- Fee is copied at admission, so later fee changes do not affect the student.
CREATE TABLE IF NOT EXISTS student_courses (
  student_id   bigint NOT NULL REFERENCES students(id),
  course_id    bigint NOT NULL REFERENCES courses(id),
  course_name  text   NOT NULL,
  fee          bigint NOT NULL CHECK (fee >= 0),
  PRIMARY KEY (student_id, course_id)
);

CREATE TABLE IF NOT EXISTS payments (
  id               bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  student_id       bigint NOT NULL REFERENCES students(id),
  branch_id        bigint NOT NULL REFERENCES branches(id),
  receipt_no       char(10) NOT NULL UNIQUE,
  amount           bigint NOT NULL CHECK (amount > 0),
  received_at      timestamptz NOT NULL,
  created_at       timestamptz NOT NULL DEFAULT now(),
  idempotency_key  uuid NOT NULL UNIQUE
);
CREATE INDEX IF NOT EXISTS ix_payments_student ON payments (student_id);
CREATE INDEX IF NOT EXISTS ix_payments_report ON payments (branch_id, received_at);

-- UNIQUE payment_id: a payment can be reversed only once.
CREATE TABLE IF NOT EXISTS reversals (
  id           bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  payment_id   bigint NOT NULL UNIQUE REFERENCES payments(id),
  reason       text   NOT NULL CHECK (length(trim(reason)) > 0),
  reversed_at  timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS ix_reversals_date ON reversals (reversed_at);

-- Payments and reversals can never be edited or deleted.
CREATE OR REPLACE FUNCTION forbid_change() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
  RAISE EXCEPTION '% rows cannot be changed or deleted', TG_TABLE_NAME;
END $$;

CREATE OR REPLACE TRIGGER payments_immutable BEFORE UPDATE OR DELETE ON payments
  FOR EACH ROW EXECUTE FUNCTION forbid_change();
CREATE OR REPLACE TRIGGER reversals_immutable BEFORE UPDATE OR DELETE ON reversals
  FOR EACH ROW EXECUTE FUNCTION forbid_change();
