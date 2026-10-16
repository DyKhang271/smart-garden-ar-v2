INSERT INTO devices (id) VALUES ('esp32-01'), ('esp32-02');
INSERT INTO plants (id, name, species, device_id, marker_id, map_x, map_y) VALUES
('plant-01', 'Cà chua 1', 'tomato', 'esp32-01', 'pot-01', 0.25, 0.40),
('plant-02', 'Cà chua 2', 'tomato', 'esp32-02', 'pot-02', 0.70, 0.55);
