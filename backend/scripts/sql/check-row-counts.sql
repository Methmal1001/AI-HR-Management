-- Row count of every user table in the current database.
-- sqlcmd -S "ISDU02\SQLEXPRESS" -E -d AI_HR_Management_DB -i check-row-counts.sql
SET NOCOUNT ON;

SELECT t.name AS TableName, SUM(p.rows) AS [Rows]
FROM sys.tables AS t
JOIN sys.partitions AS p ON p.object_id = t.object_id AND p.index_id IN (0, 1)
WHERE t.is_ms_shipped = 0
GROUP BY t.name
ORDER BY t.name;
