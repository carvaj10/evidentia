"""End-to-end tests for POST /extract across all evidence types, OCR, and error contracts."""
from __future__ import annotations

import shutil
from pathlib import Path
from uuid import uuid4

import pymupdf
import pytest
from fastapi.testclient import TestClient

from app.main import app
from scripts.generate_examples import (
    create_claim_docx,
    create_contract_pdf,
    create_receipt_image,
    create_whatsapp_exports,
)


def _find_repo_examples() -> Path | None:
    resolved = Path(__file__).resolve()
    for parent in resolved.parents:
        candidate = parent / "examples"
        if (candidate / "contracts" / "contrato_remodelacion.pdf").exists():
            return candidate
    return None


@pytest.fixture(scope="session")
def examples_dir(tmp_path_factory: pytest.TempPathFactory) -> Path:
    repo_examples = _find_repo_examples()
    if repo_examples is not None:
        return repo_examples

    # Inside isolated Docker (`make test`), only /app is mounted; generate identical fixtures.
    root = tmp_path_factory.mktemp("examples")
    create_contract_pdf(root / "contracts" / "contrato_remodelacion.pdf")
    create_claim_docx(root / "contracts" / "carta_reclamacion.docx")
    create_whatsapp_exports(
        root / "conversations" / "whatsapp_remodelacion.txt",
        root / "conversations" / "whatsapp_remodelacion.zip",
    )
    create_receipt_image(root / "receipts" / "comprobante_anticipo.png")
    return root


@pytest.fixture()
def storage_dir(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> Path:
    monkeypatch.setenv("STORAGE_PATH", str(tmp_path))
    return tmp_path


@pytest.fixture()
def client() -> TestClient:
    return TestClient(app)


def _stage_file(storage_dir: Path, src: Path, rel_path: str) -> str:
    dest = storage_dir / rel_path
    dest.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dest)
    return rel_path


def _assert_pages_and_quotes_valid(data: dict) -> None:
    pages = data["pages"]
    assert len(pages) >= 1
    numbers = [p["number"] for p in pages]
    assert numbers == list(range(1, len(pages) + 1))

    page_map = {p["number"]: p["text"] for p in pages}
    for fact in data.get("facts", []):
        if fact.get("page") and fact.get("quote"):
            assert fact["page"] in page_map
            assert fact["quote"] in page_map[fact["page"]]


def test_extract_contract_pdf(client: TestClient, storage_dir: Path, examples_dir: Path) -> None:
    rel = _stage_file(
        storage_dir,
        examples_dir / "contracts" / "contrato_remodelacion.pdf",
        "cases/c1/evidences/contrato.pdf",
    )

    resp = client.post(
        "/extract",
        json={
            "evidence_id": str(uuid4()),
            "case_id": str(uuid4()),
            "storage_path": rel,
            "type": "pdf",
            "content_type": "application/pdf",
            "extra_future_field": "ignored",
        },
    )
    assert resp.status_code == 200
    body = resp.json()
    _assert_pages_and_quotes_valid(body)

    assert len(body["pages"]) == 2
    assert "CLÁUSULA PRIMERA" in body["pages"][0]["text"]
    assert "CLÁUSULA CUARTA" in body["pages"][1]["text"]

    meta = body["metadata"]
    assert meta["pages"] == 2
    assert meta["language"] == "es"
    assert meta["author"] == "Laura Gómez"
    assert meta["ocr_used"] is False
    assert len(meta["sha256"]) == 64

    fact_kinds = {f["kind"] for f in body["facts"]}
    assert {"clause", "party", "amount", "date"}.issubset(fact_kinds)
    amounts = [f["value"] for f in body["facts"] if f["kind"] == "amount"]
    assert any("12.000.000" in a for a in amounts)
    assert any("6.000.000" in a for a in amounts)


def test_extract_scanned_pdf_triggers_ocr(
    client: TestClient, storage_dir: Path, examples_dir: Path
) -> None:
    receipt_img = examples_dir / "receipts" / "comprobante_anticipo.png"
    scanned_rel = "cases/c1/evidences/scanned_receipt.pdf"
    scanned_path = storage_dir / scanned_rel
    scanned_path.parent.mkdir(parents=True, exist_ok=True)

    # Create an image-only PDF (no selectable text layer).
    doc = pymupdf.open()
    page = doc.new_page(width=595, height=420)
    page.insert_image(page.rect, filename=str(receipt_img))
    doc.save(str(scanned_path))
    doc.close()

    resp = client.post(
        "/extract",
        json={
            "evidence_id": str(uuid4()),
            "case_id": str(uuid4()),
            "storage_path": scanned_rel,
            "type": "pdf",
            "content_type": "application/pdf",
        },
    )
    assert resp.status_code == 200
    body = resp.json()
    _assert_pages_and_quotes_valid(body)
    assert body["metadata"]["ocr_used"] is True
    text = body["pages"][0]["text"]
    assert "6.000.000" in text or "6,000,000" in text
    assert "88412" in text


def test_extract_image_ocr(client: TestClient, storage_dir: Path, examples_dir: Path) -> None:
    rel = _stage_file(
        storage_dir,
        examples_dir / "receipts" / "comprobante_anticipo.png",
        "cases/c1/evidences/comprobante.png",
    )

    resp = client.post(
        "/extract",
        json={
            "evidence_id": str(uuid4()),
            "case_id": str(uuid4()),
            "storage_path": rel,
            "type": "image",
            "content_type": "image/png",
        },
    )
    assert resp.status_code == 200
    body = resp.json()
    _assert_pages_and_quotes_valid(body)
    assert body["metadata"]["ocr_used"] is True
    assert "TRANSFERENCIA" in body["pages"][0]["text"].upper()


def test_extract_receipt_image(client: TestClient, storage_dir: Path, examples_dir: Path) -> None:
    rel = _stage_file(
        storage_dir,
        examples_dir / "receipts" / "comprobante_anticipo.png",
        "cases/c1/evidences/recibo.png",
    )

    resp = client.post(
        "/extract",
        json={
            "evidence_id": str(uuid4()),
            "case_id": str(uuid4()),
            "storage_path": rel,
            "type": "receipt",
            "content_type": "image/png",
        },
    )
    assert resp.status_code == 200
    body = resp.json()
    _assert_pages_and_quotes_valid(body)

    meta = body["metadata"]
    assert "receipt_total" in meta
    assert "6.000.000" in meta["receipt_total"]
    assert "receipt_reference" in meta
    assert "TRF-20250301-88412" in meta["receipt_reference"]


def test_extract_whatsapp_txt(client: TestClient, storage_dir: Path, examples_dir: Path) -> None:
    rel = _stage_file(
        storage_dir,
        examples_dir / "conversations" / "whatsapp_remodelacion.txt",
        "cases/c1/evidences/chat.txt",
    )

    resp = client.post(
        "/extract",
        json={
            "evidence_id": str(uuid4()),
            "case_id": str(uuid4()),
            "storage_path": rel,
            "type": "whatsapp",
            "content_type": "text/plain",
        },
    )
    assert resp.status_code == 200
    body = resp.json()
    _assert_pages_and_quotes_valid(body)

    meta = body["metadata"]
    assert meta["participants"] == ["Laura Gómez", "Carlos Méndez"]
    assert meta["deleted_messages_count"] == 1
    assert meta["media_omitted_count"] == 1
    assert meta["message_count"] == 13
    assert "date_range" in meta

    # Multiline message continuation was preserved intact.
    assert "TRF-20250301-88412" in body["pages"][0]["text"]
    assert "4.000.000" in body["pages"][0]["text"]


def test_extract_whatsapp_zip_and_ios_unicode(
    client: TestClient, storage_dir: Path, examples_dir: Path
) -> None:
    rel_zip = _stage_file(
        storage_dir,
        examples_dir / "conversations" / "whatsapp_remodelacion.zip",
        "cases/c1/evidences/chat.zip",
    )
    resp = client.post(
        "/extract",
        json={
            "evidence_id": str(uuid4()),
            "case_id": str(uuid4()),
            "storage_path": rel_zip,
            "type": "whatsapp",
            "content_type": "application/zip",
        },
    )
    assert resp.status_code == 200
    assert resp.json()["metadata"]["message_count"] == 13

    # Test iOS bracket format with invisible LRM + NNBSP + Spanish 12h meridiem.
    ios_rel = "cases/c1/evidences/ios_chat.txt"
    ios_path = storage_dir / ios_rel
    ios_path.write_text(
        "\u200e[12/03/2025, 7:42:10\u202fp.\u202fm.] Ana Ruiz: Pagué $500.000 COP hoy.\n"
        "\u200e[12/03/2025, 7:45:00\u202fp.\u202fm.] Pedro Díaz: Recibido.\n",
        encoding="utf-8",
    )
    resp_ios = client.post(
        "/extract",
        json={
            "evidence_id": str(uuid4()),
            "case_id": str(uuid4()),
            "storage_path": ios_rel,
            "type": "whatsapp",
            "content_type": "text/plain",
        },
    )
    assert resp_ios.status_code == 200
    ios_body = resp_ios.json()
    _assert_pages_and_quotes_valid(ios_body)
    assert ios_body["metadata"]["participants"] == ["Ana Ruiz", "Pedro Díaz"]
    assert "[2025-03-12 19:42] Ana Ruiz:" in ios_body["pages"][0]["text"]


def test_extract_docx_document(client: TestClient, storage_dir: Path, examples_dir: Path) -> None:
    rel = _stage_file(
        storage_dir,
        examples_dir / "contracts" / "carta_reclamacion.docx",
        "cases/c1/evidences/carta.docx",
    )

    resp = client.post(
        "/extract",
        json={
            "evidence_id": str(uuid4()),
            "case_id": str(uuid4()),
            "storage_path": rel,
            "type": "document",
            "content_type": "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        },
    )
    assert resp.status_code == 200
    body = resp.json()
    _assert_pages_and_quotes_valid(body)
    full_text = body["pages"][0]["text"]
    assert "RECLAMACIÓN FORMAL" in full_text
    # Table rows extracted cleanly.
    assert "$1.500.000 COP" in full_text
    assert body["metadata"]["author"] == "Laura Gómez"


def test_error_contracts(client: TestClient, storage_dir: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    # 1. Path traversal -> 400
    r_trav = client.post(
        "/extract",
        json={
            "evidence_id": str(uuid4()),
            "case_id": str(uuid4()),
            "storage_path": "../../etc/passwd",
            "type": "document",
            "content_type": "text/plain",
        },
    )
    assert r_trav.status_code == 400

    # 2. Missing file -> 422
    r_missing = client.post(
        "/extract",
        json={
            "evidence_id": str(uuid4()),
            "case_id": str(uuid4()),
            "storage_path": "cases/c1/evidences/does_not_exist.pdf",
            "type": "pdf",
            "content_type": "application/pdf",
        },
    )
    assert r_missing.status_code == 422

    # 3. Empty file -> 422
    empty_rel = "cases/c1/evidences/empty.txt"
    (storage_dir / empty_rel).parent.mkdir(parents=True, exist_ok=True)
    (storage_dir / empty_rel).write_bytes(b"")
    r_empty = client.post(
        "/extract",
        json={
            "evidence_id": str(uuid4()),
            "case_id": str(uuid4()),
            "storage_path": empty_rel,
            "type": "document",
            "content_type": "text/plain",
        },
    )
    assert r_empty.status_code == 422

    # 4. Corrupt PDF -> 422
    corrupt_rel = "cases/c1/evidences/corrupt.pdf"
    (storage_dir / corrupt_rel).write_bytes(b"not a real pdf binary content")
    r_corrupt = client.post(
        "/extract",
        json={
            "evidence_id": str(uuid4()),
            "case_id": str(uuid4()),
            "storage_path": corrupt_rel,
            "type": "pdf",
            "content_type": "application/pdf",
        },
    )
    assert r_corrupt.status_code == 422

    # 5. Encrypted PDF -> 422
    enc_rel = "cases/c1/evidences/encrypted.pdf"
    doc = pymupdf.open()
    p = doc.new_page()
    p.insert_text((72, 72), "Contenido secreto")
    doc.save(
        str(storage_dir / enc_rel),
        encryption=pymupdf.PDF_ENCRYPT_AES_256,
        user_pw="secret123",
        owner_pw="owner123",
    )
    doc.close()
    r_enc = client.post(
        "/extract",
        json={
            "evidence_id": str(uuid4()),
            "case_id": str(uuid4()),
            "storage_path": enc_rel,
            "type": "pdf",
            "content_type": "application/pdf",
        },
    )
    assert r_enc.status_code == 422

    # 6. Unsupported media type -> 415
    exe_rel = "cases/c1/evidences/setup.exe"
    (storage_dir / exe_rel).write_bytes(b"MZ\x90\x00dummy")
    r_unsup = client.post(
        "/extract",
        json={
            "evidence_id": str(uuid4()),
            "case_id": str(uuid4()),
            "storage_path": exe_rel,
            "type": "document",
            "content_type": "application/x-msdownload",
        },
    )
    assert r_unsup.status_code == 415

    # 7. File too large -> 413
    monkeypatch.setenv("MAX_FILE_BYTES", "10")
    big_rel = "cases/c1/evidences/big.txt"
    (storage_dir / big_rel).write_text("This text has way more than ten bytes.", encoding="utf-8")
    r_big = client.post(
        "/extract",
        json={
            "evidence_id": str(uuid4()),
            "case_id": str(uuid4()),
            "storage_path": big_rel,
            "type": "document",
            "content_type": "text/plain",
        },
    )
    assert r_big.status_code == 413
