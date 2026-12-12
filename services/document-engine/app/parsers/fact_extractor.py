"""Fact extraction over normalized pages: dates, amounts, parties, and contract clauses.

Every extracted fact carries `page` and a `quote` guaranteed to be an exact substring of
`pages[page - 1].text`, matching the citation guarantees required by the AI Engine.
"""
from __future__ import annotations

import re

from app.normalizers import normalize_amount, normalize_date_to_iso, normalize_party_name
from app.schemas.contracts import EvidenceFact, ExtractedPage

# Spanish & English month names for textual dates ("15 de marzo de 2025", "March 15, 2025").
_MONTHS_ES = (
    "enero|febrero|marzo|abril|mayo|junio|julio|agosto|"
    "septiembre|setiembre|octubre|noviembre|diciembre"
)
_MONTHS_EN = (
    "january|february|march|april|may|june|july|august|"
    "september|october|november|december"
)

_DATE_PATTERNS = [
    # 15 de marzo de 2025 / 15 de marzo del 2025
    re.compile(
        rf"\b\d{{1,2}}\s+de\s+(?:{_MONTHS_ES})\s+(?:de|del)\s+\d{{4}}\b",
        re.IGNORECASE,
    ),
    # March 15, 2025
    re.compile(
        rf"\b(?:{_MONTHS_EN})\s+\d{{1,2}},?\s+\d{{4}}\b",
        re.IGNORECASE,
    ),
    # ISO YYYY-MM-DD
    re.compile(r"\b(?:19|20)\d{2}-\d{2}-\d{2}\b"),
    # DD/MM/YYYY or DD-MM-YYYY
    re.compile(r"\b\d{1,2}[/\-]\d{1,2}[/\-](?:19|20)\d{2}\b"),
]

# Monetary amounts with explicit currency symbol or currency code/word.
_AMOUNT_RE = re.compile(
    r"(?:"
    r"(?:US\$|COP|USD|MXN|EUR|PEN|ARS|CLP|€|\$)\s*\d{1,3}(?:[.,]\d{3})*(?:[.,]\d{1,2})?(?:\s*(?:COP|USD|MXN|EUR|pesos|d[oó]lares|euros))?"
    r"|"
    r"\b\d{1,3}(?:[.,]\d{3})+(?:[.,]\d{1,2})?\s*(?:COP|USD|MXN|EUR|pesos|d[oó]lares|euros)\b"
    r")",
    re.IGNORECASE,
)

# Contractual/legal role + name patterns.
_PARTY_RE = re.compile(
    r"\b(?P<role>Arrendador(?:a)?|Arrendatario|Arrendataria|Contratante|Contratista|"
    r"Propietario|Propietaria|Inquilino|Inquilina|Vendedor(?:a)?|Comprador(?:a)?|"
    r"Cliente|Proveedor(?:a)?|Demandante|Demandado|Demandada|Prestador(?:a)?|"
    r"Beneficiario|Beneficiaria|Titular|Remitente|Pagador(?:a)?)"
    r"\s*[:\-]\s*(?P<name>[A-ZÁÉÍÓÚÑ][A-Za-záéíóúñÁÉÍÓÚÑ0-9 .,&\-]{2,70}?)(?=\s*(?:[,;\n(]|con\s+C\.?C\.?|identificad|NIT|DNI|$))",
    re.IGNORECASE,
)

# Clauses / articles in contracts ("CLÁUSULA PRIMERA.- ...", "Cláusula 3: ...", "ARTÍCULO 5.- ...").
_CLAUSE_RE = re.compile(
    r"^(?P<header>(?:CL[ÁA]USULA|ART[ÍI]CULO|SECCI[ÓO]N)\s+"
    r"(?:PRIMERA|SEGUNDA|TERCERA|CUARTA|QUINTA|SEXTA|S[ÉE]PTIMA|OCTAVA|NOVENA|D[ÉE]CIMA|"
    r"UND[ÉE]CIMA|DUOD[ÉE]CIMA|\d+[\wº°.]*)"
    r"[^\n]{0,180})",
    re.IGNORECASE | re.MULTILINE,
)


def _extract_quote_window(text: str, start: int, end: int, radius: int = 80) -> str:
    """Return a clean verbatim substring from `text` surrounding [start, end)."""
    line_start = text.rfind("\n", 0, start)
    line_start = 0 if line_start == -1 else line_start + 1
    line_end = text.find("\n", end)
    line_end = len(text) if line_end == -1 else line_end

    # If the whole line is reasonably short, quote the exact line verbatim.
    if (line_end - line_start) <= 260:
        return text[line_start:line_end].strip()

    win_start = max(line_start, start - radius)
    win_end = min(line_end, end + radius)
    return text[win_start:win_end].strip()


def extract_facts_from_pages(
    pages: list[ExtractedPage],
    existing_facts: list[EvidenceFact] | None = None,
) -> list[EvidenceFact]:
    """Extract normalized dates, amounts, parties, and clauses across all pages."""
    facts: list[EvidenceFact] = list(existing_facts or [])
    seen: set[tuple[str, str, int | None]] = {
        (f.kind, f.value.lower(), f.page) for f in facts
    }

    def _add(fact: EvidenceFact) -> None:
        key = (fact.kind, fact.value.lower(), fact.page)
        if key in seen:
            return
        seen.add(key)
        facts.append(fact)

    for page in pages:
        text = page.text
        if not text:
            continue
        source_ref = f"Página {page.number}"

        # 1. Contract clauses
        for match in _CLAUSE_RE.finditer(text):
            clause_line = match.group("header").strip()
            _add(
                EvidenceFact(
                    kind="clause",
                    value=clause_line[:180],
                    source_ref=source_ref,
                    page=page.number,
                    quote=clause_line,
                )
            )

        # 2. Contractual / legal parties
        for match in _PARTY_RE.finditer(text):
            role = match.group("role").strip()
            name = normalize_party_name(match.group("name"))
            if len(name) < 3:
                continue
            quote = _extract_quote_window(text, match.start(), match.end())
            _add(
                EvidenceFact(
                    kind="party",
                    value=f"{name} ({role})",
                    source_ref=source_ref,
                    page=page.number,
                    quote=quote,
                )
            )

        # 3. Monetary amounts
        for match in _AMOUNT_RE.finditer(text):
            raw_amount = match.group(0)
            norm = normalize_amount(raw_amount)
            # Filter false hits like lone "$0" noise if needed, keep valid amounts with digits.
            if not any(ch.isdigit() for ch in norm):
                continue
            quote = _extract_quote_window(text, match.start(), match.end())
            _add(
                EvidenceFact(
                    kind="amount",
                    value=norm,
                    source_ref=source_ref,
                    page=page.number,
                    quote=quote,
                )
            )

        # 4. Dates
        for pattern in _DATE_PATTERNS:
            for match in pattern.finditer(text):
                raw_date = match.group(0).strip()
                iso = normalize_date_to_iso(raw_date, include_time=False)
                if not iso:
                    continue
                quote = _extract_quote_window(text, match.start(), match.end())
                _add(
                    EvidenceFact(
                        kind="date",
                        value=raw_date,
                        timestamp=iso,
                        source_ref=source_ref,
                        page=page.number,
                        quote=quote,
                    )
                )

    return facts
