from app.agents.spec import AgentSpec

# Prompt: app/prompts/verifier.md
AGENT = AgentSpec(name="verifier", reads=("investigator",))
