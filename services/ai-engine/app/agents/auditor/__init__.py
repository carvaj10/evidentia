from app.agents.spec import AgentSpec

# Prompt: app/prompts/auditor.md
AGENT = AgentSpec(name="auditor", reads=("investigator", "verifier", "contractual", "negotiator"))
