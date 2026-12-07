-- sql/03-email-log.sql (bt04-3.3)
-- Remembers which registrationId already got its confirmation email, so the worker is idempotent:
-- Kafka delivers at-least-once, a replayed event must not send a second email.
-- The postgres image runs this file only on an EMPTY volume: after editing it, run docker compose down -v.

CREATE TABLE email_log (
  registration_id INT PRIMARY KEY,
  member_email    VARCHAR(150) NOT NULL,
  sent_at         TIMESTAMPTZ NOT NULL DEFAULT now()
);
