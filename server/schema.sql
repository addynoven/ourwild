CREATE TABLE IF NOT EXISTS worlds (
  id TEXT PRIMARY KEY,
  key_hash TEXT NOT NULL,
  name TEXT NOT NULL,
  maker TEXT NOT NULL,
  first TEXT NOT NULL,
  version INTEGER NOT NULL,
  rev INTEGER NOT NULL,
  hidden INTEGER NOT NULL,
  day TEXT NOT NULL
);

-- who: a keyed hash of the world and the address, kept 30 days at most.
CREATE TABLE IF NOT EXISTS reports (
  world TEXT NOT NULL,
  who TEXT NOT NULL,
  at INTEGER NOT NULL,
  PRIMARY KEY (world, who)
);

-- who: a keyed hash of the day and the address, gone the next day.
CREATE TABLE IF NOT EXISTS shares (
  who TEXT NOT NULL,
  day TEXT NOT NULL,
  n INTEGER NOT NULL,
  PRIMARY KEY (who, day)
);

CREATE TABLE IF NOT EXISTS counts (
  day TEXT NOT NULL,
  what TEXT NOT NULL,
  n INTEGER NOT NULL,
  PRIMARY KEY (day, what)
);
