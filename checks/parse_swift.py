"""Syntax-only parse of the Swift sources in a folder and the folders under it, with tree-sitter. Not a compile.

    python checks/parse_swift.py ios
"""
import sys, pathlib
import tree_sitter_swift
from tree_sitter import Language, Parser

lang = Language(tree_sitter_swift.language())
parser = Parser(lang)
root = pathlib.Path(sys.argv[1])
paths = sorted(root.rglob("*.swift"))
if not paths:
    print(f"no Swift files in {root}")
    sys.exit(1)
bad = 0
for path in paths:
    src = path.read_bytes()
    tree = parser.parse(src)
    problems = []
    def walk(node):
        if node.type == "ERROR" or node.is_missing:
            line = node.start_point[0] + 1
            text = src[node.start_byte:node.end_byte].decode(errors="replace").splitlines()
            problems.append((line, node.type, text[0][:80] if text else ""))
        for child in node.children:
            walk(child)
    walk(tree.root_node)
    print(f"{path.relative_to(root).as_posix()}: {len(src.splitlines())} lines, {'OK' if not problems else f'{len(problems)} problem(s)'}")
    for p in problems[:10]:
        print("   line", *p)
    bad += len(problems)
sys.exit(1 if bad else 0)
