"""Read this project's explicit, non-evaluated package metadata."""
from pathlib import Path
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parent.parent
PROJECT = ROOT / "src/NkkinSoft.Charts/NkkinSoft.Charts.csproj"


def property_value(name: str, project: Path = PROJECT) -> str | None:
    matches = ET.parse(project).getroot().findall(f"PropertyGroup/{name}")
    if len(matches) > 1:
        raise ValueError(f"Ambiguous package metadata: {name}")
    return matches[0].text.strip() if matches and matches[0].text else None
