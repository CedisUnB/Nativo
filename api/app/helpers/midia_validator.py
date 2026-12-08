import os
import uuid
from urllib.parse import unquote, urlparse
from werkzeug.utils import secure_filename

EXTENSOES_POR_CATEGORIA = {
    "imagem": {"jpg", "jpeg", "png", "webp", "gif", "heic", "heif"},
    "audio": {"mp3", "wav", "m4a", "aac", "ogg", "opus", "flac", "webm", "3gp", "amr"},
    "video": {"mp4", "mov", "avi", "mkv", "webm", "3gp", "m4v"},
}

EXTENSOES_PERMITIDAS_TODAS = set().union(*EXTENSOES_POR_CATEGORIA.values())

LIMITES_BYTES_POR_CATEGORIA = {
    "imagem": 10 * 1024 * 1024,  # 10 MB
    "audio": 20 * 1024 * 1024,   # 20 MB
    "video": 50 * 1024 * 1024,   # 50 MB
}

MIME_PREFIXOS_PERMITIDOS = {
    "imagem": ("image/",),
    "audio": ("audio/", "video/mp4", "video/3gpp", "video/webm"),
    "video": ("video/",),
}

MIME_GENERICOS = {"", "application/octet-stream", None}


def _obter_tamanho_arquivo(file):
    stream = file.stream
    pos_atual = stream.tell()
    stream.seek(0, os.SEEK_END)
    tamanho = stream.tell()
    stream.seek(pos_atual)
    return tamanho


def _identificar_categoria(extensao, content_type=""):
    if content_type.startswith("audio/") and extensao in EXTENSOES_POR_CATEGORIA["audio"]:
        return "audio"
    if content_type.startswith("video/") and extensao in EXTENSOES_POR_CATEGORIA["video"]:
        return "video"
    if content_type.startswith("image/") and extensao in EXTENSOES_POR_CATEGORIA["imagem"]:
        return "imagem"
    for categoria in ("imagem", "video", "audio"):
        if extensao in EXTENSOES_POR_CATEGORIA[categoria]:
            return categoria
    return None


def validar_arquivo_midia(file, categoria="qualquer"):
    """Valida nome, extensão, MIME e tamanho de um arquivo enviado via upload.

    Retorna (extensao, None) em caso de sucesso ou (None, mensagem_erro) em caso de falha.
    """
    if not file or not file.filename or not file.filename.strip():
        return None, "Arquivo inválido"

    if "." not in file.filename:
        return None, "Arquivo sem extensão não é permitido"

    extensao = file.filename.rsplit(".", 1)[1].lower().strip()
    content_type = (file.content_type or "").split(";")[0].strip().lower()

    if categoria == "qualquer":
        if extensao not in EXTENSOES_PERMITIDAS_TODAS:
            return None, f"Extensão '.{extensao}' não é permitida"
        categoria_efetiva = _identificar_categoria(extensao, content_type)
    else:
        extensoes_categoria = EXTENSOES_POR_CATEGORIA.get(categoria, set())
        if extensao not in extensoes_categoria:
            return None, f"Extensão '.{extensao}' não é permitida para {categoria}"
        categoria_efetiva = categoria

    if content_type not in MIME_GENERICOS:
        prefixos = MIME_PREFIXOS_PERMITIDOS.get(categoria_efetiva, ())
        if not any(content_type.startswith(p) for p in prefixos):
            return None, f"Tipo de conteúdo '{content_type}' não é permitido para {categoria_efetiva}"

    limite_bytes = LIMITES_BYTES_POR_CATEGORIA[categoria_efetiva]
    tamanho = _obter_tamanho_arquivo(file)
    if tamanho > limite_bytes:
        limite_mb = limite_bytes // (1024 * 1024)
        return None, f"Arquivo excede o tamanho máximo permitido de {limite_mb}MB para {categoria_efetiva}"

    return extensao, None


def gerar_nome_unico(filename, extensao):
    nome_seguro = secure_filename(filename or "")
    if not nome_seguro:
        return f"{uuid.uuid4()}.{extensao}"
    return f"{uuid.uuid4()}_{nome_seguro}"


def extrair_caminho_blob(url_midia, bucket_name=None):
    """Extrai o caminho interno do objeto no Supabase Storage ou Firebase/GCS a partir da URL."""
    if not url_midia:
        return None

    parsed_url = urlparse(url_midia)
    path = parsed_url.path or ""

    # Formato Supabase Storage: /storage/v1/object/(public|authenticated|sign)/<bucket>/<caminho>
    # ou /storage/v1/object/<bucket>/<caminho>
    if "/storage/v1/object/" in path:
        resto = path.split("/storage/v1/object/", 1)[1].lstrip("/")
        for prefixo in ("public/", "authenticated/", "sign/"):
            if resto.startswith(prefixo):
                resto = resto[len(prefixo):]
                break
        if bucket_name and resto.startswith(f"{bucket_name}/"):
            return unquote(resto[len(bucket_name) + 1:]).lstrip("/")
        if "/" in resto:
            return unquote(resto.split("/", 1)[1]).lstrip("/")
        return unquote(resto).lstrip("/")

    # Formato Firebase Storage: /v0/b/<bucket>/o/<caminho_codificado>
    if "/o/" in path:
        caminho = path.split("/o/", 1)[1]
        return unquote(caminho).lstrip("/")

    # Formato Google Cloud Storage (blob.public_url): /<bucket>/<caminho>
    caminho = unquote(path).lstrip("/")
    if bucket_name and caminho.startswith(f"{bucket_name}/"):
        return caminho[len(bucket_name) + 1:]

    return caminho
