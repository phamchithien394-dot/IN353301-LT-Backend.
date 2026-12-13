-- sql/02-seed.sql
-- Dữ liệu mẫu: 5 thành viên (có thành viên chưa đăng ký), 4 khoá học (có khoá chưa có đăng ký),
-- và 6 lượt đăng ký bao phủ đủ 3 trạng thái: pending, confirmed, cancelled.

INSERT INTO members (full_name, email) VALUES
  ('Nguyễn Văn An',   'an.nguyen@eduhub.vn'),
  ('Trần Thị Bình',   'binh.tran@eduhub.vn'),
  ('Lê Hoàng Cường',  'cuong.le@eduhub.vn'),
  ('Phạm Minh Dũng',  'dung.pham@eduhub.vn'),
  ('Võ Thị Em',       'em.vo@eduhub.vn');

INSERT INTO courses (title, capacity) VALUES
  ('Lập trình Back End với ASP.NET Core', 30),
  ('Cơ sở dữ liệu PostgreSQL thực hành',  25),
  ('Thiết kế RESTful API chuẩn hoá',      20),
  ('Docker và Triển khai dịch vụ',        15);

-- Thành viên 5 (Võ Thị Em) chưa đăng ký khoá nào.
-- Khoá học 4 (Docker và Triển khai dịch vụ) chưa có lượt đăng ký nào.
INSERT INTO registrations (member_id, course_id, status) VALUES
  (1, 1, 'confirmed'),
  (1, 2, 'pending'),
  (2, 1, 'confirmed'),
  (2, 2, 'confirmed'),
  (3, 2, 'cancelled'),
  (4, 3, 'pending');
