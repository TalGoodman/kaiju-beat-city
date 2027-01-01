-- What people wrote. There is no name, no address and no time of day in here.
CREATE TABLE IF NOT EXISTS messages (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  day TEXT NOT NULL,
  kind TEXT NOT NULL CHECK (kind IN ('problem', 'idea', 'praise')),
  version TEXT,
  text TEXT NOT NULL CHECK (length(text) BETWEEN 3 AND 1000),
  delete_code TEXT NOT NULL UNIQUE, -- Scrambled. Only the sender has the real one.
  spam_since TEXT
) STRICT;
CREATE INDEX IF NOT EXISTS messages_by_day ON messages (day);

-- Only to limit how much one sender can send. Emptied every hour.
CREATE TABLE IF NOT EXISTS senders (
  code TEXT NOT NULL,
  at INTEGER NOT NULL
) STRICT;
CREATE INDEX IF NOT EXISTS senders_by_code ON senders (code, at);
