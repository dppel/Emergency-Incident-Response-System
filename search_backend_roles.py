import os
import re

backend_dir = r"c:\Users\dppel\Downloads\Kartes\Kartes"

for root, dirs, files in os.walk(backend_dir):
    for file in files:
        if file.endswith('.cs'):
            path = os.path.join(root, file)
            try:
                with open(path, 'r', encoding='utf-8') as f:
                    content = f.read()
                    if "Roles" in content or "Authorize" in content:
                        print(f"Role/Auth reference in: {path}")
                        # Print the lines containing it
                        lines = content.split('\n')
                        for i, line in enumerate(lines):
                            if "Roles" in line or "Authorize" in line:
                                print(f"  Line {i+1}: {line.strip()}")
            except Exception as e:
                pass
