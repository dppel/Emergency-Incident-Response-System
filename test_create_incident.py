import urllib.request
import json

url = "http://localhost:5191/api/incidents"
payload = {
    "Street": "Τσιμισκή 10, Θεσσαλονίκη",
    "Latitude": 40.633,
    "Longitude": 22.944,
    "EventType": "Κλοπή / Διάρρηξη",
    "Description": "Δοκιμαστικό συμβάν",
    "Priority": "Υψηλή",
    "Status": "Ενεργό"
}

data = json.dumps(payload).encode('utf-8')
req = urllib.request.Request(
    url, 
    data=data, 
    headers={'Content-Type': 'application/json'},
    method='POST'
)

try:
    with urllib.request.urlopen(req) as response:
        status_code = response.getcode()
        body = response.read().decode('utf-8')
        print(f"Status Code: {status_code}")
        print(f"Response Content: {body}")
except urllib.error.HTTPError as e:
    print(f"HTTP Error: {e.code}")
    print(f"Error Content: {e.read().decode('utf-8')}")
except Exception as e:
    print(f"Error connecting to API: {e}")
