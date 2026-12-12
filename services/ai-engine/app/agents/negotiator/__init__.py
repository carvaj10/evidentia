from app.agents.spec import AgentSpec

# Prompt: app/prompts/negotiator.md
AGENT = AgentSpec(name="negotiator", reads=("investigator", "verifier", "contractual"))
