import psycopg2

try:
    conn = psycopg2.connect(
        host="localhost",
        database="incidentdb",
        user="postgres",
        password="1234"
    )
    cur = conn.cursor()
    
    # Get all tables
    cur.execute("""
        SELECT table_name 
        FROM information_schema.tables 
        WHERE table_schema = 'public'
    """)
    tables = cur.fetchall()
    print("Tables in database:")
    for t in tables:
        print(f" - {t[0]}")
        
    # Get columns of Incidents table
    cur.execute("""
        SELECT column_name, data_type, is_nullable
        FROM information_schema.columns
        WHERE table_name = 'Incidents'
    """)
    columns = cur.fetchall()
    print("\nIncidents Columns:")
    for col in columns:
        print(f" - {col[0]}: {col[1]} (Nullable: {col[2]})")
        
    # Get all rows in Incidents
    cur.execute("SELECT COUNT(*) FROM \"Incidents\"")
    count = cur.fetchone()[0]
    print(f"\nTotal incidents: {count}")
    
    # Get all users and roles
    cur.execute("""
        SELECT u."UserName", r."Name" 
        FROM "AspNetUsers" u
        LEFT JOIN "AspNetUserRoles" ur ON u."Id" = ur."UserId"
        LEFT JOIN "AspNetRoles" r ON ur."RoleId" = r."Id"
    """)
    users = cur.fetchall()
    print("\nUsers and roles:")
    for u in users:
        print(f" - User: {u[0]}, Role: {u[1]}")
        
    cur.close()
    conn.close()
except Exception as e:
    print(f"Error: {e}")
