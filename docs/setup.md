# Puesta en marcha

```bash
git clone <repo> && cd evidentia
git checkout develop
cp .env.example .env      # rellena ANTHROPIC_API_KEY
make up
```

Si algo falla: `make logs s=<servicio>`.
