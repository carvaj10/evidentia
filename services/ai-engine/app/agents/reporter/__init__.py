from app.agents.spec import AgentSpec

# Prompt: app/prompts/reporter.md
AGENT = AgentSpec(name="reporter", reads=("investigator", "verifier", "contractual", "negotiator"))
