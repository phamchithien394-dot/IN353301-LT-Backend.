-- sql/01-schema.sql
-- Schema cho hệ thống quản lý đăng ký khoá học EduHub mini (BT02)

CREATE TABLE members (
  id        INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  full_name VARCHAR(100) NOT NULL,
  email     VARCHAR(150) NOT NULL UNIQUE
);

CREATE TABLE courses (
  id       INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  title    VARCHAR(200) NOT NULL,
  capacity INT NOT NULL CHECK (capacity > 0)
);

CREATE TABLE registrations (
  id        INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  member_id INT NOT NULL REFERENCES members(id) ON DELETE CASCADE,
  course_id INT NOT NULL REFERENCES courses(id) ON DELETE CASCADE,
  status    VARCHAR(20) NOT NULL DEFAULT 'pending'
            CHECK (status IN ('pending', 'confirmed', 'cancelled')),
  UNIQUE (member_id, course_id)
);
