"""Generate realistic Spanish dispute examples in ../../examples/ for tests and demo."""
from __future__ import annotations

import json
import zipfile
from pathlib import Path

import pymupdf
from docx import Document
from PIL import Image, ImageDraw, ImageFont

_HERE = Path(__file__).resolve()
REPO_ROOT = _HERE.parents[3] if len(_HERE.parents) > 3 else _HERE.parents[-1]
EXAMPLES_DIR = REPO_ROOT / "examples"


def create_contract_pdf(target: Path) -> None:
    target.parent.mkdir(parents=True, exist_ok=True)
    doc = pymupdf.open()
    doc.set_metadata(
        {
            "title": "Contrato de Prestación de Servicios de Remodelación - Apto 402",
            "author": "Laura Gómez",
            "creationDate": "D:20250301100000Z",
        }
    )

    page1 = doc.new_page(width=595, height=842)
    p1_text = """CONTRATO DE PRESTACIÓN DE SERVICIOS DE REMODELACIÓN

Ciudad y fecha: Bogotá D.C., 1 de marzo de 2025

PARTES DEL CONTRATO
Contratante: Laura Gómez, identificada con C.C. 1.020.450.321.
Contratista: Carlos Méndez - Reformas Integrales S.A.S., identificado con NIT 901.345.678-2.

CLÁUSULA PRIMERA.- OBJETO DEL CONTRATO
El Contratista se obliga a ejecutar la remodelación integral de cocina y baño principal
del Apartamento 402, Edificio Parque Norte, incluyendo demolición, enchape, plomería,
pintura e instalación de muebles, entregando la obra terminada y a satisfacción.

CLÁUSULA SEGUNDA.- VALOR Y FORMA DE PAGO
El valor total acordado para la obra es de $12.000.000 COP (doce millones de pesos),
pagaderos así:
1. Anticipo del 50%: $6.000.000 COP pagados el 1 de marzo de 2025 mediante transferencia bancaria.
2. Saldo final del 50%: $6.000.000 COP contra entrega a satisfacción el 31 de marzo de 2025.

CLÁUSULA TERCERA.- PLAZO DE ENTREGA
El plazo máximo e improrrogable de entrega total de la obra es el 31 de marzo de 2025.
"""
    page1.insert_text((50, 60), p1_text, fontsize=11, fontname="helv")

    page2 = doc.new_page(width=595, height=842)
    p2_text = """CLÁUSULA CUARTA.- MATERIALES Y COSTOS ADICIONALES
El precio pactado incluye todos los materiales básicos y mano de obra especializada.
Ningún costo adicional podrá ser cobrado al Contratante sin aprobación previa y por escrito
firmada por ambas partes antes de la compra.

CLÁUSULA QUINTA.- PENALIDAD POR RETRASO
En caso de incumplimiento injustificado en la fecha de entrega del 31 de marzo de 2025,
el Contratista reconocerá una penalidad de $150.000 COP por cada día calendario de retraso,
descontable del saldo final o exigible mediante reclamación directa.

CLÁUSULA SEXTA.- GARANTÍA DE OBRA
El Contratista otorga garantía de 12 meses sobre defectos de instalación y filtraciones,
contados a partir de la firma del acta de entrega.

Firmado en Bogotá D.C. el 1 de marzo de 2025.

____________________________          ____________________________
Laura Gómez                           Carlos Méndez
Contratante                           Contratista - Reformas Integrales S.A.S.
"""
    page2.insert_text((50, 60), p2_text, fontsize=11, fontname="helv")

    doc.save(str(target))
    doc.close()


def create_claim_docx(target: Path) -> None:
    target.parent.mkdir(parents=True, exist_ok=True)
    doc = Document()
    doc.core_properties.author = "Laura Gómez"
    doc.add_heading("CARTA DE RECLAMACIÓN FORMAL POR INCUMPLIMIENTO", level=1)
    doc.add_paragraph("Bogotá D.C., 10 de abril de 2025")
    doc.add_paragraph("Contratante: Laura Gómez")
    doc.add_paragraph("Contratista: Carlos Méndez - Reformas Integrales S.A.S.")
    doc.add_paragraph(
        "Por medio de la presente dejo constancia formal de que, transcurridos 10 días calendario "
        "desde la fecha límite de entrega pactada (31 de marzo de 2025), la obra del Apartamento 402 "
        "permanece inconclusa y sin instalación de muebles ni plomería."
    )
    table = doc.add_table(rows=3, cols=3)
    headers = ["Concepto", "Fecha", "Valor"]
    rows = [
        ["Anticipo pagado (Ref TRF-20250301-88412)", "01/03/2025", "$6.000.000 COP"],
        ["Penalidad acumulada (10 días x $150.000)", "10/04/2025", "$1.500.000 COP"],
    ]
    for idx, h in enumerate(headers):
        table.rows[0].cells[idx].text = h
    for r_idx, row in enumerate(rows, start=1):
        for c_idx, val in enumerate(row):
            table.rows[r_idx].cells[c_idx].text = val
    doc.save(str(target))


def create_whatsapp_exports(txt_target: Path, zip_target: Path) -> None:
    txt_target.parent.mkdir(parents=True, exist_ok=True)
    content = (
        "28/02/2025, 18:10 - Los mensajes y las llamadas están cifrados de extremo a extremo.\n"
        "28/02/2025, 18:15 - Laura Gómez: Hola Carlos, te confirmo que mañana firmamos el contrato "
        "de remodelación por $12.000.000 COP.\n"
        "28/02/2025, 18:22 - Carlos Méndez: Perfecto Laura, mañana a las 10 a. m. nos vemos. "
        "Te aseguro que entregamos el 31 de marzo de 2025 sin falta.\n"
        "01/03/2025, 11:05 - Laura Gómez: Listo Carlos, ya te transferí el anticipo de $6.000.000 COP.\n"
        "Te adjunto el comprobante TRF-20250301-88412.\n"
        "01/03/2025, 11:06 - Laura Gómez: <Multimedia omitido>\n"
        "01/03/2025, 11:18 - Carlos Méndez: Recibidos los $6.000.000 COP completos, gracias! "
        "El lunes arrancamos demolición.\n"
        "18/03/2025, 15:40 - Laura Gómez: Carlos, pasé hoy por el apartamento y no había nadie trabajando.\n"
        "18/03/2025, 16:05 - Carlos Méndez: Tuvimos un retraso con el proveedor de cerámica, pero "
        "mañana retomamos y cumplimos la entrega del 31 de marzo.\n"
        "25/03/2025, 19:30 - Carlos Méndez: Laura, necesito que me transfieras $2.500.000 COP adicionales "
        "para comprar materiales extra o no puedo continuar la obra.\n"
        "25/03/2025, 19:45 - Laura Gómez: Eso no está en el contrato, la Cláusula Cuarta dice claramente "
        "que los materiales están incluidos y cualquier extra requiere aprobación escrita previa.\n"
        "01/04/2025, 09:00 - Laura Gómez: Hoy ya pasó el 31 de marzo y la cocina sigue sin terminar.\n"
        "05/04/2025, 14:12 - Carlos Méndez: Se eliminó este mensaje\n"
        "05/04/2025, 14:15 - Carlos Méndez: Laura nosotros nunca fijamos una fecha exacta de entrega "
        "en el contrato y además tú solo me diste $4.000.000 COP de anticipo.\n"
        "05/04/2025, 14:20 - Laura Gómez: Eso es falso, tengo el contrato firmado el 1 de marzo y el "
        "comprobante bancario por $6.000.000 COP donde tú mismo confirmaste recibido.\n"
    )
    txt_target.write_text(content, encoding="utf-8")

    with zipfile.ZipFile(zip_target, "w", compression=zipfile.ZIP_DEFLATED) as zf:
        zf.writestr("_chat.txt", content.encode("utf-8"))


def _load_font(size: int) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    for candidate in (
        "C:/Windows/Fonts/arial.ttf",
        "C:/Windows/Fonts/segoeui.ttf",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
    ):
        if Path(candidate).exists():
            return ImageFont.truetype(candidate, size=size)
    return ImageFont.load_default(size=size)


def create_receipt_image(target: Path) -> None:
    target.parent.mkdir(parents=True, exist_ok=True)
    img = Image.new("RGB", (1100, 760), color=(255, 255, 255))
    draw = ImageDraw.Draw(img)

    font_title = _load_font(34)
    font_body = _load_font(26)

    draw.rectangle([30, 30, 1070, 730], outline=(40, 40, 40), width=3)
    lines = [
        ("BANCO NACIONAL DE COLOMBIA", font_title),
        ("COMPROBANTE DE TRANSFERENCIA BANCARIA", font_title),
        ("", font_body),
        ("Referencia: TRF-20250301-88412", font_body),
        ("Fecha de transaccion: 01/03/2025", font_body),
        ("Estado: APROBADA", font_body),
        ("", font_body),
        ("Remitente: Laura Gomez", font_body),
        ("Beneficiario: Carlos Mendez - Reformas Integrales SAS", font_body),
        ("Concepto: Anticipo 50 por ciento contrato remodelacion Apto 402", font_body),
        ("", font_body),
        ("VALOR TRANSFERIDO: $6.000.000 COP", font_title),
    ]

    y = 65
    for text, font in lines:
        if text:
            draw.text((70, y), text, fill=(15, 15, 15), font=font)
        y += 52

    img.save(str(target), format="PNG")


def create_demo_case() -> None:
    demo_dir = EXAMPLES_DIR / "demo-cases" / "remodelacion-apto-402"
    demo_dir.mkdir(parents=True, exist_ok=True)

    pdf_path = EXAMPLES_DIR / "contracts" / "contrato_remodelacion.pdf"
    docx_path = EXAMPLES_DIR / "contracts" / "carta_reclamacion.docx"
    wa_txt_path = EXAMPLES_DIR / "conversations" / "whatsapp_remodelacion.txt"
    wa_zip_path = EXAMPLES_DIR / "conversations" / "whatsapp_remodelacion.zip"
    receipt_path = EXAMPLES_DIR / "receipts" / "comprobante_anticipo.png"

    create_contract_pdf(pdf_path)
    create_claim_docx(docx_path)
    create_whatsapp_exports(wa_txt_path, wa_zip_path)
    create_receipt_image(receipt_path)

    manifest = {
        "title": "Incumplimiento de contrato de remodelacion - Apartamento 402",
        "description": (
            "Laura Gomez contrato a Carlos Mendez (Reformas Integrales S.A.S.) el 1 de marzo de 2025 "
            "para remodelar el Apartamento 402 por $12.000.000 COP con entrega el 31 de marzo de 2025. "
            "Tras pagar el anticipo de $6.000.000 COP, el contratista incumplio el plazo, exigio "
            "$2.500.000 COP adicionales sin aprobacion escrita y luego nego tanto la fecha de entrega "
            "como el valor del anticipo recibido."
        ),
        "evidences": [
            {
                "type": "pdf",
                "content_type": "application/pdf",
                "file": "../../contracts/contrato_remodelacion.pdf",
            },
            {
                "type": "receipt",
                "content_type": "image/png",
                "file": "../../receipts/comprobante_anticipo.png",
            },
            {
                "type": "whatsapp",
                "content_type": "text/plain",
                "file": "../../conversations/whatsapp_remodelacion.txt",
            },
            {
                "type": "document",
                "content_type": "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                "file": "../../contracts/carta_reclamacion.docx",
            },
        ],
        "expected_contradictions": [
            "Fecha de entrega: el contrato (Clausula Tercera, pag. 1) y WhatsApp (28/02/2025) fijan el 31 de marzo de 2025, pero el 05/04/2025 Carlos niega haber fijado fecha exacta.",
            "Valor del anticipo: el comprobante TRF-20250301-88412 y el propio mensaje de Carlos del 01/03/2025 confirman $6.000.000 COP, pero el 05/04/2025 afirma haber recibido solo $4.000.000 COP.",
            "Costos adicionales: el 25/03/2025 exige $2.500.000 COP extra, contradiciendo la Clausula Cuarta (pag. 2) que exige aprobacion escrita previa.",
        ],
    }
    (demo_dir / "case.json").write_text(
        json.dumps(manifest, ensure_ascii=False, indent=2) + "\n",
        encoding="utf-8",
    )


if __name__ == "__main__":
    create_demo_case()
    print("Generated Evidentia example files successfully.")
