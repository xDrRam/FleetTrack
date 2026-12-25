CREATE TABLE IF NOT EXISTS machines (
    id                     INT AUTO_INCREMENT PRIMARY KEY,
    serial_number          VARCHAR(40)   NOT NULL UNIQUE,
    name                   VARCHAR(80)   NOT NULL,
    type                   VARCHAR(20)   NOT NULL,
    engine_hours           DECIMAL(10,2) NOT NULL,
    last_service_hours     DECIMAL(10,2) NOT NULL,
    service_interval_hours INT           NOT NULL
);

CREATE TABLE IF NOT EXISTS readings (
    id             BIGINT AUTO_INCREMENT PRIMARY KEY,
    machine_id     INT           NOT NULL,
    engine_hours   DECIMAL(10,2) NOT NULL,
    fuel_percent   DECIMAL(5,2)  NOT NULL,
    coolant_temp_c DECIMAL(5,2)  NOT NULL,
    recorded_at    DATETIME(3)   NOT NULL,
    INDEX ix_readings_machine (machine_id, id),
    FOREIGN KEY (machine_id) REFERENCES machines (id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS alerts (
    id          BIGINT AUTO_INCREMENT PRIMARY KEY,
    machine_id  INT          NOT NULL,
    type        VARCHAR(20)  NOT NULL,
    message     VARCHAR(200) NOT NULL,
    created_at  DATETIME(3)  NOT NULL,
    resolved_at DATETIME(3)  NULL,
    INDEX ix_alerts_open (machine_id, resolved_at),
    FOREIGN KEY (machine_id) REFERENCES machines (id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS service_records (
    id           INT AUTO_INCREMENT PRIMARY KEY,
    machine_id   INT           NOT NULL,
    engine_hours DECIMAL(10,2) NOT NULL,
    notes        VARCHAR(500)  NOT NULL,
    performed_at DATETIME(3)   NOT NULL,
    FOREIGN KEY (machine_id) REFERENCES machines (id) ON DELETE CASCADE
);
