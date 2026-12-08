import os
from urllib.parse import quote

import requests

from app.helpers.midia_validator import extrair_caminho_blob


class StorageService:
    """Serviço de armazenamento de mídia utilizando Supabase Storage via REST API."""

    TIMEOUT_SEGUNDOS = 60

    @classmethod
    def _obter_configuracao(cls):
        supabase_url = (os.getenv("SUPABASE_URL") or "").strip().rstrip("/")
        api_key = (
            os.getenv("SUPABASE_SERVICE_ROLE_KEY")
            or os.getenv("SUPABASE_SECRET_KEY")
            or ""
        ).strip()
        bucket = (os.getenv("SUPABASE_STORAGE_BUCKET") or "").strip()

        faltando = []
        if not supabase_url:
            faltando.append("SUPABASE_URL")
        if not api_key:
            faltando.append("SUPABASE_SERVICE_ROLE_KEY")
        if not bucket:
            faltando.append("SUPABASE_STORAGE_BUCKET")

        if faltando:
            raise RuntimeError(
                f"Configuração do Supabase Storage ausente no .env: {', '.join(faltando)}"
            )

        return supabase_url, api_key, bucket

    @staticmethod
    def _montar_headers(api_key, content_type=None, upsert=False):
        headers = {"apikey": api_key}
        # Chaves secretas novas (sb_secret_...) não são JWTs e não devem ir no header Authorization Bearer.
        if not api_key.startswith("sb_"):
            headers["Authorization"] = f"Bearer {api_key}"
        if content_type:
            headers["Content-Type"] = content_type
        if upsert:
            headers["x-upsert"] = "true"
        return headers

    @classmethod
    def upload_arquivo(cls, file_stream, caminho_destino, content_type=None):
        """Envia um arquivo para o bucket público no Supabase Storage e retorna a URL pública."""
        supabase_url, api_key, bucket = cls._obter_configuracao()

        caminho_normalizado = caminho_destino.lstrip("/")
        bucket_codificado = quote(bucket, safe="")
        caminho_codificado = quote(caminho_normalizado, safe="/")

        url_upload = f"{supabase_url}/storage/v1/object/{bucket_codificado}/{caminho_codificado}"

        if hasattr(file_stream, "seek"):
            file_stream.seek(0)
        conteudo = file_stream.read() if hasattr(file_stream, "read") else file_stream

        headers = cls._montar_headers(
            api_key,
            content_type=content_type or "application/octet-stream",
            upsert=True,
        )

        response = requests.post(
            url_upload,
            headers=headers,
            data=conteudo,
            timeout=cls.TIMEOUT_SEGUNDOS,
        )

        if not response.ok:
            detalhe = cls._extrair_erro_resposta(response)
            raise RuntimeError(
                f"Erro no upload para o Supabase Storage ({response.status_code}): {detalhe}"
            )

        return f"{supabase_url}/storage/v1/object/public/{bucket_codificado}/{caminho_codificado}"

    @classmethod
    def excluir_arquivo(cls, caminho_arquivo):
        """Remove um arquivo do bucket no Supabase Storage pelo caminho interno."""
        if not caminho_arquivo:
            return False

        supabase_url, api_key, bucket = cls._obter_configuracao()
        bucket_codificado = quote(bucket, safe="")
        url_delete = f"{supabase_url}/storage/v1/object/{bucket_codificado}"

        headers = cls._montar_headers(api_key, content_type="application/json")
        response = requests.delete(
            url_delete,
            headers=headers,
            json={"prefixes": [caminho_arquivo.lstrip("/")]},
            timeout=cls.TIMEOUT_SEGUNDOS,
        )

        if response.status_code == 404:
            return False

        if not response.ok:
            detalhe = cls._extrair_erro_resposta(response)
            raise RuntimeError(
                f"Erro ao remover arquivo do Supabase Storage ({response.status_code}): {detalhe}"
            )

        return True

    @classmethod
    def excluir_por_url(cls, url_midia):
        """Extrai o caminho a partir da URL pública e exclui o objeto no Supabase Storage."""
        if not url_midia:
            return False

        bucket = (os.getenv("SUPABASE_STORAGE_BUCKET") or "").strip() or None
        caminho = extrair_caminho_blob(url_midia, bucket_name=bucket)
        if not caminho:
            return False

        return cls.excluir_arquivo(caminho)

    @staticmethod
    def _extrair_erro_resposta(response):
        try:
            payload = response.json()
            if isinstance(payload, dict):
                return payload.get("message") or payload.get("error") or str(payload)
        except ValueError:
            pass
        return response.text or "Erro desconhecido"
