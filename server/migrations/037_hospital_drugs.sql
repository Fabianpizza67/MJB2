-- CityGame database, version 37: injuries, doctors, the hospital, and the invented drugs. Only adds six tables. No existing row, column or table changes or
-- goes away, so an older server keeps working on a database that has this. Every statement can run again.
--
-- Going back: stop the new server first, then run this line, because an older server does not know the jobs of the hospital and would stop at the daily pay of a
-- day that is not paid yet (pay those days by hand if there are any):
--   UPDATE duty_days SET paid = 1 WHERE job IN ('doctor', 'chief') AND paid = 0;
-- Then start the old server. It skips those two jobs in the table of jobs. An older server knows no injuries: everybody is simply healthy there. It does
-- not know the new things in people's pockets either (first aid kits, seeds and so on); it leaves those rows alone, and they are back with the new server.
-- If the tables must really go, by hand and after a backup:
--   DROP TABLE body_injuries;
--   DROP TABLE body_states;
--   DROP TABLE doctor_papers;
--   DROP TABLE hospital_log;
--   DROP TABLE drug_users;
--   DROP TABLE drug_pieces;

-- injury = part of the body (0 head, 1 chest, 2 left arm, 3 right arm, 4 left leg, 5 right leg) times 4 plus the kind (0 bruise, 1 cut, 2 break, 3 head).
CREATE TABLE IF NOT EXISTS body_injuries (
    account_id BIGINT NOT NULL,
    injury INT NOT NULL,
    severity INT NOT NULL,
    bleeding INT NOT NULL,
    bandaged TINYINT(1) NOT NULL,
    treated TINYINT(1) NOT NULL,
    seconds_left DOUBLE NOT NULL,
    PRIMARY KEY (account_id, injury)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- in_bed: logged out in a hospital bed at saved_at, so the hours away count for getting better.
CREATE TABLE IF NOT EXISTS body_states (
    account_id BIGINT NOT NULL,
    sickness INT NOT NULL,
    sick_seconds DOUBLE NOT NULL,
    in_bed TINYINT(1) NOT NULL,
    saved_at DATETIME NOT NULL,
    PRIMARY KEY (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS doctor_papers (
    account_id BIGINT NOT NULL,
    course_at DATETIME NULL,
    passed_at DATETIME NULL,
    asked_at DATETIME NULL,
    days INT NOT NULL,
    last_day VARCHAR(10) NOT NULL,
    treat_day VARCHAR(10) NOT NULL,
    treated INT NOT NULL,
    skill_sum DOUBLE NOT NULL,
    chief_since DATETIME NULL,
    chief_days INT NOT NULL,
    PRIMARY KEY (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- What the hospital did and what it cost.
CREATE TABLE IF NOT EXISTS hospital_log (
    id BIGINT NOT NULL,
    at DATETIME NOT NULL,
    kind VARCHAR(20) NOT NULL,
    account_id BIGINT NOT NULL,
    doctor_id BIGINT NOT NULL,
    amount_cents BIGINT NOT NULL,
    detail VARCHAR(120) NOT NULL,
    PRIMARY KEY (id),
    KEY ix_hospital_log_account (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS drug_users (
    account_id BIGINT NOT NULL,
    points DOUBLE NOT NULL,
    points_at DATETIME NOT NULL,
    last_drug VARCHAR(20) NOT NULL,
    last_use DATETIME NULL,
    crash_seconds DOUBLE NOT NULL,
    sold_day VARCHAR(10) NOT NULL,
    sold_dealer INT NOT NULL,
    sold_buyers INT NOT NULL,
    detox_paid TINYINT(1) NOT NULL,
    PRIMARY KEY (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- kind: 0 a plant tent, 1 a lab table. home: number of a home, 0 = none. company: id of a company, 0 = none.
CREATE TABLE IF NOT EXISTS drug_pieces (
    id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    kind INT NOT NULL,
    home INT NOT NULL,
    company BIGINT NOT NULL,
    x DOUBLE NOT NULL,
    y DOUBLE NOT NULL,
    z DOUBLE NOT NULL,
    yaw DOUBLE NOT NULL,
    drug VARCHAR(20) NOT NULL,
    grown_seconds DOUBLE NOT NULL,
    watered_at DATETIME NULL,
    dry_seconds DOUBLE NOT NULL,
    PRIMARY KEY (id),
    KEY ix_drug_pieces_account (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
