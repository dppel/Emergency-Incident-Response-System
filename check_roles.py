import psycopg2

try:
    conn = psycopg2.connect(
        host="localhost",
        database="incidentdb",
        user="postgres",
        password="1234"
    )
    cur = conn.cursor()
    cur.execute("SELECT \"Id\", \"Name\" FROM \"AspNetRoles\"")
    roles = cur.fetchall()
    print("AspNetRoles content:")
    for r in roles:
        print(f"Id: {r[0]}, Name: {r[1]}")
    cur.close()
    conn.close()
except Exception as e:
    print(f"Error: {e}")
