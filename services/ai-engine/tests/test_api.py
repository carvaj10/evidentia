"""API tests with a fake model: no test ever calls Claude."""
from types import SimpleNamespace
from uuid import uuid4

import pytest
from fastapi.testclient import TestClient

from app.errors import unavailable
from app.main import app, get_llm
from app.providers.claude import _parsed
from app.schemas.contracts import AgentOutput, Citation, Finding

CASE_ID = str(uuid4())
EVIDENCE_ID = str(uuid4())


def request_body(scope: str = "document", evidences: int = 1) -> dict:
    return {
        "scope": scope,
        "case": {"id": CASE_ID, "title": "Lavadora defectuosa", "description": "Pagué 450 EUR.", "status": "analyzing"},
        "evidences": [
            {
                "id": EVIDENCE_ID if i == 0 else str(uuid4()),
                "case_id": CASE_ID,
                "type": "receipt",
                "file_name": f"recibo-{i}.pdf",
                "sha256": "abc",
                "status": "processed",
                "pages": [{"number": 1, "text": "Total: 450 EUR"}],
            }
            for i in range(evidences)
        ],
    }


class FakeModel:
    def __init__(self, error: Exception | None = None) -> None:
        self.calls: list[tuple[str, str, str]] = []
        self.error = error

    async def generate(self, context: str, instructions: str, agent: str) -> AgentOutput:
        self.calls.append((agent, context, instructions))
        if self.error:
            raise self.error
        citation = Citation(source="evidence", evidence_id=EVIDENCE_ID, page=1, quote="Total: 450 EUR")
        return AgentOutput(
            summary=f"{agent} summary",
            confidence=0.8,
            findings=[Finding(title=f"{agent} finding", severity="high", citations=[citation])],
        )


@pytest.fixture
def model():
    fake = FakeModel()
    app.dependency_overrides[get_llm] = lambda: fake
    yield fake
    app.dependency_overrides.clear()


@pytest.fixture
def client():
    return TestClient(app)


def test_run_agent_returns_analysis_for_one_document(client, model):
    response = client.post("/agents/investigator/run", json=request_body())

    assert response.status_code == 200
    body = response.json()
    assert body["agent"] == "investigator"
    assert body["scope"] == "document"
    assert body["case_id"] == CASE_ID
    assert body["evidence_id"] == EVIDENCE_ID
    assert body["findings"][0]["citations"][0] == {
        "source": "evidence", "evidence_id": EVIDENCE_ID, "page": 1, "quote": "Total: 450 EUR",
    }
    # The page text reaches the model with its id and number, so it can be quoted and cited.
    _, context, _ = model.calls[0]
    assert f'evidence_id="{EVIDENCE_ID}"' in context
    assert '<page number="1">\nTotal: 450 EUR\n</page>' in context


def test_run_agent_rejects_document_scope_without_exactly_one_evidence(client, model):
    response = client.post("/agents/investigator/run", json=request_body(evidences=2))

    assert response.status_code == 422
    assert model.calls == []


def test_run_agent_rejects_unknown_agent(client, model):
    assert client.post("/agents/lawyer/run", json=request_body()).status_code == 422


def test_case_analysis_runs_every_agent_in_dependency_order(client, model):
    response = client.post("/workflows/case-analysis", json=request_body(scope="case", evidences=2))

    assert response.status_code == 200
    agents = [analysis["agent"] for analysis in response.json()]
    assert agents == ["investigator", "verifier", "contractual", "negotiator", "reporter", "auditor"]
    assert all(analysis["scope"] == "case" and analysis["evidence_id"] is None for analysis in response.json())

    order = [agent for agent, _, _ in model.calls]
    assert order[0] == "investigator"
    assert set(order[1:3]) == {"verifier", "contractual"}
    assert order[3] == "negotiator"
    assert set(order[4:]) == {"reporter", "auditor"}

    # The negotiator reads what the three agents before it concluded.
    negotiator_instructions = next(i for agent, _, i in model.calls if agent == "negotiator")
    for previous in ("investigator", "verifier", "contractual"):
        assert f"{previous} summary" in negotiator_instructions

    # Every agent gets the same system prompt, so Claude can cache it.
    assert len({context for _, context, _ in model.calls}) == 1


def test_case_analysis_rejects_document_scope(client, model):
    assert client.post("/workflows/case-analysis", json=request_body()).status_code == 422


def test_request_too_large_returns_413(client, model, monkeypatch):
    from app.config import settings as settings_module

    settings_module.get_settings.cache_clear()
    monkeypatch.setenv("MAX_INPUT_CHARS", "10")
    try:
        response = client.post("/agents/investigator/run", json=request_body())
    finally:
        settings_module.get_settings.cache_clear()

    assert response.status_code == 413
    assert model.calls == []


def test_model_unavailable_returns_503(client):
    app.dependency_overrides[get_llm] = lambda: FakeModel(error=unavailable("llm_unavailable", "down"))
    try:
        response = client.post("/workflows/case-analysis", json=request_body(scope="case"))
    finally:
        app.dependency_overrides.clear()

    assert response.status_code == 503
    assert response.json()["code"] == "llm_unavailable"


@pytest.mark.parametrize(
    ("stop_reason", "parsed_output", "status"),
    [("refusal", None, 422), ("max_tokens", None, 502)],
)
def test_unusable_model_answers_map_to_status(stop_reason, parsed_output, status):
    response = SimpleNamespace(stop_reason=stop_reason, parsed_output=parsed_output)

    with pytest.raises(Exception) as raised:
        _parsed(response, "investigator")

    assert raised.value.status_code == status
