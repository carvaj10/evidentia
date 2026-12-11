from app.agents.spec import AgentSpec

# Prompt: app/prompts/contractual.md
AGENT = AgentSpec(name="contractual", reads=("investigator",))
