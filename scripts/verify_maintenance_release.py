"""Check the 2.x maintenance tag before building or publishing packages."""

import os
import re
import subprocess
import sys
from pathlib import Path
from xml.etree import ElementTree


def git(*args):
    return subprocess.check_output(["git", *args], text=True).strip()


def verify():
    env = os.environ
    tag = env["GITHUB_REF_NAME"]
    if (env["GITHUB_REPOSITORY"] != "GaTTGeng/HelmSharp"
            or env["GITHUB_EVENT_NAME"] != "push"
            or env["GITHUB_REF_TYPE"] != "tag"
            or env["GITHUB_REF_PROTECTED"] != "true"
            or env["GITHUB_REF"] != f"refs/tags/{tag}"):
        raise ValueError("Expected a protected release tag push in GaTTGeng/HelmSharp.")
    if not re.fullmatch(r"2\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)", tag):
        raise ValueError("Expected a stable 2.MINOR.PATCH version without a prefix.")
    if not re.fullmatch(r"[0-9a-f]{40}", env["GITHUB_SHA"]):
        raise ValueError("Expected a full event commit ID.")

    git("fetch", "--no-tags", "origin", "refs/heads/maintenance/2.x")
    commits = {git("rev-parse", "--verify", f"{ref}^{{commit}}")
               for ref in ("FETCH_HEAD", "HEAD", env["GITHUB_REF"], env["GITHUB_SHA"])}
    if len(commits) != 1:
        raise ValueError("The tag, checkout and event must identify the current maintenance/2.x tip.")

    versions = ElementTree.parse("src/Directory.Build.props").findall("./PropertyGroup/Version")
    if [v.text for v in versions] != [tag]:
        raise ValueError("The tag must match Version in src/Directory.Build.props.")
    return tag


if __name__ == "__main__":
    try:
        version = verify()
    except (ValueError, KeyError, OSError, ElementTree.ParseError, subprocess.CalledProcessError) as error:
        sys.exit(str(error))
    with Path(os.environ["GITHUB_ENV"]).open("a", encoding="utf-8") as output:
        output.write(f"PACKAGE_VERSION={version}\nASSEMBLY_FILE_VERSION={version}.0\n")
