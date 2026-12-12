"""What the agents of one request share: the case and its evidence, rendered once, plus what the
agents before them concluded.

Page text goes in verbatim, with explicit ids and page numbers, because every citation has to
quote it exactly and point to `evidence_id` + `page`.
"""
import json

from app.config.settings import Settings
from app.errors import too_large
from app.schemas.contracts import AgentOutput, AnalysisRequest


def render_context(request: AnalysisRequest, settings: Settings) -> str:
    case = request.case
    parts = [
        "<case>",
        f"<title>{case.title}</title>",
        f"<description>\n{case.description or '(no description)'}\n</description>",
        "</case>",
    ]

    for evidence in request.evidences:
        parts.append(f'<evidence evidence_id="{evidence.id}" type="{evidence.type}" file_name="{evidence.file_name}">')
        for page in evidence.pages:
            parts.append(f'<page number="{page.number}">\n{page.text}\n</page>')
        parts.append("</evidence>")

    context = "\n".join(parts)

    if len(context) > settings.max_input_chars:
        raise too_large("The case and its evidence are too long to analyze in one request")

    return context


def render_previous(previous: dict[str, AgentOutput]) -> str:
    if not previous:
        return ""

    reports = {name: output.model_dump(exclude_defaults=True) for name, output in previous.items()}
    return "<previous_agents>\n" + json.dumps(reports, ensure_ascii=False, indent=1) + "\n</previous_agents>"
