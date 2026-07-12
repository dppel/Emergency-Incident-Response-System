import os
import re

desktop_dir = r"c:\Users\dppel\Downloads\Kartes\kartes.desktop"

pattern = re.compile(r"\bUserWindow\b")

for root, dirs, files in os.walk(desktop_dir):
    for file in files:
        if file.endswith(('.cs', '.xaml')):
            if file in ("UserWindow.xaml", "UserWindow.xaml.cs"):
                continue
            path = os.path.join(root, file)
            try:
                with open(path, 'r', encoding='utf-8') as f:
                    content = f.read()
                    if pattern.search(content):
                        print(f"Exact match found in: {path}")
            except Exception as e:
                pass
