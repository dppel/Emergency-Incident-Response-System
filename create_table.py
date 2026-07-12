import psycopg2

try:
    conn = psycopg2.connect(
        host="localhost",
        database="incidentdb",
        user="postgres",
        password="1234"
    )
    cur = conn.cursor()
    
    # Create UserIdentityMappings table
    cur.execute("""
        CREATE TABLE IF NOT EXISTS "UserIdentityMappings" (
            "Email" VARCHAR(256) PRIMARY KEY,
            "PersistentId" VARCHAR(64) NOT NULL,
            "FullName" VARCHAR(256) NOT NULL
        )
    """)
    conn.commit()
    print("Table UserIdentityMappings created successfully (or already exists).")
    
    cur.close()
    conn.close()
except Exception as e:
    print(f"Error creating table: {e}")
