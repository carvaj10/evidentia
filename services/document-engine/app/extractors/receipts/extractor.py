"""Receipt & invoice extractor: reuses Image/PDF extraction and parses vendor, total, date, ref."""
from __future__ import annotations

import re
from pathlib import Path

from app.config import Settings
from app.errors import unsupported_media_type
from app.extractors.base import ExtractorOutput
from app.extractors.documents import extract_document
from app.extractors.images import extract_image
from app.extractors.pdf import extract_pdf
from app.normalizers import normalize_amount, normalize_date_to_iso, normalize_party_name
from app.schemas.contracts import EvidenceFact
from app.validators import IMAGE_EXTENSIONS, IMAGE_MIME_TYPES

_TOTAL_LINE_RE = re.compile(
    r"(?:total(?:\s+a\s+pagar)?|valor(?:\s+pagado|\s+transferido|\s+total)?|monto|importe|pago\s+realizado)"
    r"\s*[:\-]?\s*(?P<amount>(?:COP|USD|MXN|EUR|US\$|\$|€)\s*[\d.,]+(?:\s*(?:COP|USD|MXN|EUR|pesos))?|[\d.,]+\s*(?:COP|USD|MXN|EUR|pesos))",
    re.IGNORECASE,
)

_VENDOR_LABEL_RE = re.compile(
    r"(?:emisor|beneficiario|comercio|establecimiento|raz[oó]n\s+social|destinatario|titular\s+destino|a\s+nombre\s+de)"
    r"\s*[:\-]\s*(?P<vendor>[^\n]{2,80})",
    re.IGNORECASE,
)

_REF_RE = re.compile(
    r"(?:ref(?:erencia)?|comprobante|operaci[oó]n|transacci[oó]n|factura|recibo)\s*(?:n[oº°.#]*)?\s*[:\-]\s*(?P<ref>[A-Za-z0-9\-_/]{4,40})",
    re.IGNORECASE,
)

_DATE_LABEL_RE = re.compile(
    r"(?:fecha(?:\s+de\s+(?:pago|transacci[oó]n|emisi[oó]n|operaci[oó]n))?|date)\s*[:\-]\s*(?P<date>[^\n]{6,40})",
    re.IGNORECASE,
)


def extract_receipt(
    file_path: Path,
    content_type: str,
    settings: Settings,
) -> ExtractorOutput:
    """Extract text from a receipt (image, PDF, or text) and pull structured receipt facts."""
    ext = file_path.suffix.lower()
    mime = content_type.split(";")[0].strip().lower()

    if ext == ".pdf" or mime == "application/pdf":
        base = extract_pdf(file_path, settings)
    elif ext in IMAGE_EXTENSIONS or mime in IMAGE_MIME_TYPES:
        base = extract_image(file_path, settings)
    elif ext == ".txt" or mime == "text/plain":
        base = extract_document(file_path, content_type, settings)
    else:
        raise unsupported_media_type(f"Unsupported receipt format: {ext or mime}")

    receipt_facts: list[EvidenceFact] = []
    receipt_meta: dict[str, str] = {}

    for page in base.pages:
        text = page.text
        lines = [line.strip() for line in text.split("\n") if line.strip()]

        # 1. Vendor / beneficiary
        vendor_match = _VENDOR_LABEL_RE.search(text)
        if vendor_match:
            vendor = normalize_party_name(vendor_match.group("vendor"))
            if vendor:
                receipt_meta.setdefault("receipt_issuer", vendor)
                receipt_facts.append(
                    EvidenceFact(
                        kind="party",
                        value=vendor,
                        source_ref=f"Recibo (Página {page.number})",
                        page=page.number,
                        quote=vendor_match.group(0).strip(),
                    )
                )
        elif lines and "receipt_issuer" not in receipt_meta:
            # Fallback: first non-numeric header line on page 1.
            for candidate in lines[:3]:
                if len(candidate) >= 3 and any(ch.isalpha() for ch in candidate):
                    header_clean = normalize_party_name(candidate)
                    receipt_meta["receipt_issuer"] = header_clean
                    receipt_facts.append(
                        EvidenceFact(
                            kind="party",
                            value=header_clean,
                            source_ref=f"Encabezado recibo (Página {page.number})",
                            page=page.number,
                            quote=candidate,
                        )
                    )
                    break

        # 2. Total / Paid amount
        for match in _TOTAL_LINE_RE.finditer(text):
            amount_norm = normalize_amount(match.group("amount"))
            receipt_meta.setdefault("receipt_total", amount_norm)
            receipt_facts.append(
                EvidenceFact(
                    kind="amount",
                    value=amount_norm,
                    source_ref=f"Total recibo (Página {page.number})",
                    page=page.number,
                    quote=match.group(0).strip(),
                )
            )

        # 3. Receipt date
        date_match = _DATE_LABEL_RE.search(text)
        if date_match:
            raw_date = date_match.group("date").strip()
            iso_date = normalize_date_to_iso(raw_date)
            if iso_date:
                receipt_meta.setdefault("receipt_date", iso_date)
                receipt_facts.append(
                    EvidenceFact(
                        kind="date",
                        value=raw_date,
                        timestamp=iso_date,
                        source_ref=f"Fecha recibo (Página {page.number})",
                        page=page.number,
                        quote=date_match.group(0).strip(),
                    )
                )

        # 4. Transaction / Invoice reference
        ref_match = _REF_RE.search(text)
        if ref_match:
            ref_val = ref_match.group("ref").strip()
            receipt_meta.setdefault("receipt_reference", ref_val)
            receipt_facts.append(
                EvidenceFact(
                    kind="other",
                    value=f"Referencia: {ref_val}",
                    source_ref=f"Referencia recibo (Página {page.number})",
                    page=page.number,
                    quote=ref_match.group(0).strip(),
                )
            )

    base.metadata.update(receipt_meta)
    base.facts = receipt_facts + base.facts
    return base
