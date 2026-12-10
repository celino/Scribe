"""tools/release.py: the Release commit's subject may carry GitHub's squash suffix (title and "(#N)"), never another version.

Run with: python3 -I -m unittest discover -s tests -p 'test_*.py'
"""
import importlib.util
import os
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent


def load():
    old = os.getcwd()
    os.chdir(ROOT)   # release.py reads tools/mod.json at import
    try:
        spec = importlib.util.spec_from_file_location("release", ROOT / "tools" / "release.py")
        mod = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(mod)
        return mod
    finally:
        os.chdir(old)


class ReleaseSubject(unittest.TestCase):
    def test_subjects(self):
        ok = load().is_release_subject
        for s in ("Release 1.2.3", "Release 1.2.3: stop the save growing (#13)", "Release 1.2.3 (#13)"):
            self.assertTrue(ok(s, "1.2.3"), s)
        for s in ("Release 1.2.30", "Release 1.2.3.1", "Release 1.2.4", "release 1.2.3", "Fix Release 1.2.3", "Release 11.2.3"):
            self.assertFalse(ok(s, "1.2.3"), s)


if __name__ == "__main__":
    unittest.main()
