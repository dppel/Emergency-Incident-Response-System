import os

desktop_dir = r"c:\Users\dppel\Downloads\Kartes\kartes.desktop"

for root, dirs, files in os.walk(desktop_dir):
    for file in files:
        if file.endswith('.cs'):
            path = os.path.join(root, file)
            try:
                with open(path, 'r', encoding='utf-8') as f:
                    content = f.read()
                    if "_userRole" in content or "Role" in content:
                        print(f"Role reference in: {path}")
                        # Print lines containing it
                        lines = content.split('\n')
                        for i, line in enumerate(lines):
                            if "_userRole" in line or "Role" in line:
                                print(f"  Line {i+1}: {line.strip()}")
            except Exception as e:
                pass
