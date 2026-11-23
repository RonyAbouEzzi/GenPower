CREATE TABLE IF NOT EXISTS collector_areas (
    CollectorId varchar(255) NOT NULL,
    AreaId varchar(36) NOT NULL,
    PRIMARY KEY (CollectorId, AreaId),
    FOREIGN KEY (CollectorId) REFERENCES management_asp_net_users(Id) ON DELETE CASCADE,
    FOREIGN KEY (AreaId) REFERENCES areas(Id) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS collector_meter_visits (
    SubscriptionId varchar(36) NOT NULL,
    Period varchar(7) NOT NULL,
    ManagerId varchar(255) NOT NULL,
    CollectorId varchar(255) NOT NULL,
    CollectedAt datetime(6) NOT NULL,
    PRIMARY KEY (SubscriptionId, Period, ManagerId),
    FOREIGN KEY (SubscriptionId) REFERENCES subscriptions(Id) ON DELETE CASCADE,
    KEY IX_collector_meter_visits_period (Period)
) ENGINE=InnoDB;

-- Use the same spherical radius as GenPower's coverage rules.
CREATE OR REPLACE SQL SECURITY INVOKER VIEW collector_subscribers AS
SELECT ca.CollectorId, s.Id AS SubscriptionId, s.CustomerId, a.Id AS AreaId
FROM collector_areas ca
JOIN management_asp_net_users u ON u.Id = ca.CollectorId
JOIN areas a ON a.Id = ca.AreaId AND a.ManagerId = u.ManagerId AND a.IsActive = 1
JOIN generator_coverage gc ON gc.AreaId = a.Id
JOIN subscriptions s ON s.GeneratorId = gc.GeneratorId AND s.ManagerId = a.ManagerId AND s.Status = 'Active'
JOIN customers c ON c.Id = s.CustomerId
WHERE CASE
    WHEN c.Latitude BETWEEN -90 AND 90 AND c.Longitude BETWEEN -180 AND 180
        AND a.Latitude BETWEEN -90 AND 90 AND a.Longitude BETWEEN -180 AND 180
        AND a.RadiusMeters BETWEEN 1 AND 100000
    THEN ST_Distance_Sphere(POINT(IF(c.Longitude = -180, 180, c.Longitude), c.Latitude),
             POINT(IF(a.Longitude = -180, 180, a.Longitude), a.Latitude), 6371008.8) <= a.RadiusMeters + 0.01
    ELSE c.Latitude IS NULL AND c.Longitude IS NULL AND c.AreaId = a.Id
END;
