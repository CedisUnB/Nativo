import pytest
from io import BytesIO
from unittest.mock import patch, MagicMock
from flask import Flask
from app.routes.UploadRoute import bp as upload_bp
from app.routes.UsuarioRoute import bp as usuario_bp
from app.helpers.midia_validator import extrair_caminho_blob, validar_arquivo_midia
from app.services.StorageService import StorageService


AUTH_HEADERS = {"Authorization": "Bearer token-valido"}


@pytest.fixture
def client():
    app = Flask(__name__)
    app.register_blueprint(upload_bp)
    app.register_blueprint(usuario_bp)
    app.testing = True
    with app.test_client() as client:
        yield client


def test_upload_midia_sem_token(client):
    fake_file = (BytesIO(b"conteudo binario"), "video.mp4")

    response = client.post(
        '/upload_midia',
        data={'file': fake_file, 'pasta': 'traducoes'},
        content_type='multipart/form-data',
    )

    assert response.status_code == 401
    assert "Token JWT" in response.json['erro']


@patch('app.middlewares.autenticar_jwt.jwt.decode', return_value={"usuario_id": "user-1"})
@patch('app.routes.UploadRoute.StorageService.upload_arquivo')
def test_upload_midia_sucesso(mock_upload, _mock_jwt, client):
    url_esperada = "https://projeto.supabase.co/storage/v1/object/public/midias/traducoes/arquivo.mp4"
    mock_upload.return_value = url_esperada

    fake_file = (BytesIO(b"conteudo binario"), "video.mp4")

    response = client.post(
        '/upload_midia',
        data={'file': fake_file, 'pasta': 'traducoes'},
        headers=AUTH_HEADERS,
        content_type='multipart/form-data',
    )

    assert response.status_code == 200
    assert response.json['mensagem'] == "Upload concluído com sucesso"
    assert response.json['url'] == url_esperada

    mock_upload.assert_called_once()
    caminho_chamado = mock_upload.call_args[0][1]
    assert caminho_chamado.startswith("traducoes/")
    assert caminho_chamado.endswith(".mp4")


@patch('app.middlewares.autenticar_jwt.jwt.decode', return_value={"usuario_id": "user-1"})
def test_upload_midia_sem_arquivo(_mock_jwt, client):
    response = client.post(
        '/upload_midia',
        data={'pasta': 'traducoes'},
        headers=AUTH_HEADERS,
        content_type='multipart/form-data',
    )

    assert response.status_code == 400
    assert response.json['erro'] == "Nenhum arquivo enviado"


@patch('app.middlewares.autenticar_jwt.jwt.decode', return_value={"usuario_id": "user-1"})
def test_upload_midia_pasta_nao_permitida(_mock_jwt, client):
    fake_file = (BytesIO(b"conteudo"), "foto.png")

    response = client.post(
        '/upload_midia',
        data={'file': fake_file, 'pasta': 'pasta_invasora'},
        headers=AUTH_HEADERS,
        content_type='multipart/form-data',
    )

    assert response.status_code == 400
    assert "não é permitida" in response.json['erro']


@patch('app.middlewares.autenticar_jwt.jwt.decode', return_value={"usuario_id": "user-1"})
def test_upload_midia_nome_arquivo_vazio(_mock_jwt, client):
    fake_file = (BytesIO(b"conteudo"), "")

    response = client.post(
        '/upload_midia',
        data={'file': fake_file, 'pasta': 'perfis'},
        headers=AUTH_HEADERS,
        content_type='multipart/form-data',
    )

    assert response.status_code == 400
    assert response.json['erro'] == "Arquivo inválido"


@patch('app.middlewares.autenticar_jwt.jwt.decode', return_value={"usuario_id": "user-1"})
def test_upload_midia_extensao_nao_permitida(_mock_jwt, client):
    fake_file = (BytesIO(b"malicioso"), "script.exe")

    response = client.post(
        '/upload_midia',
        data={'file': fake_file, 'pasta': 'perfis'},
        headers=AUTH_HEADERS,
        content_type='multipart/form-data',
    )

    assert response.status_code == 400
    assert "não é permitida" in response.json['erro']


@patch('app.middlewares.autenticar_jwt.jwt.decode', return_value={"usuario_id": "user-1"})
def test_upload_midia_excede_tamanho_maximo(_mock_jwt, client):
    arquivo_grande = (BytesIO(b"0" * (11 * 1024 * 1024)), "foto.jpg")

    response = client.post(
        '/upload_midia',
        data={'file': arquivo_grande, 'pasta': 'perfis'},
        headers=AUTH_HEADERS,
        content_type='multipart/form-data',
    )

    assert response.status_code == 400
    assert "tamanho máximo" in response.json['erro']


@patch('app.middlewares.autenticar_jwt.jwt.decode', return_value={"usuario_id": "user-1"})
@patch('app.routes.UploadRoute.StorageService.upload_arquivo')
def test_upload_midia_erro_storage(mock_upload, _mock_jwt, client):
    mock_upload.side_effect = RuntimeError("Falha de conexão com o Storage")

    fake_file = (BytesIO(b"conteudo"), "foto.png")

    response = client.post(
        '/upload_midia',
        data={'file': fake_file, 'pasta': 'comunidade'},
        headers=AUTH_HEADERS,
        content_type='multipart/form-data',
    )

    assert response.status_code == 500
    assert "Falha de conexão com o Storage" in response.json['erro']


@patch('app.middlewares.autenticar_jwt.jwt.decode', return_value={"usuario_id": "user-1"})
@patch('app.routes.UsuarioRoute.StorageService.upload_arquivo')
def test_upload_usuario_gera_nome_unico_com_uuid(mock_upload, _mock_jwt, client):
    mock_upload.return_value = "https://projeto.supabase.co/storage/v1/object/public/midias/uploads/unico.jpg"

    r1 = client.post(
        '/upload',
        data={'file': (BytesIO(b"img1"), "avatar.jpg")},
        headers=AUTH_HEADERS,
        content_type='multipart/form-data',
    )
    r2 = client.post(
        '/upload',
        data={'file': (BytesIO(b"img2"), "avatar.jpg")},
        headers=AUTH_HEADERS,
        content_type='multipart/form-data',
    )

    assert r1.status_code == 200
    assert r2.status_code == 200
    caminho1 = mock_upload.call_args_list[0][0][1]
    caminho2 = mock_upload.call_args_list[1][0][1]
    assert caminho1.startswith("uploads/") and caminho1.endswith(".jpg")
    assert caminho2.startswith("uploads/") and caminho2.endswith(".jpg")
    assert caminho1 != caminho2


@patch('app.middlewares.autenticar_jwt.jwt.decode', return_value={"usuario_id": "user-1"})
def test_upload_usuario_rejeita_extensao_invalida(_mock_jwt, client):
    response = client.post(
        '/upload',
        data={'file': (BytesIO(b"dados"), "arquivo.pdf")},
        headers=AUTH_HEADERS,
        content_type='multipart/form-data',
    )

    assert response.status_code == 400
    assert "não é permitida" in response.json['erro']


def test_extrair_caminho_blob_supabase_public_url():
    url = "https://xyz.supabase.co/storage/v1/object/public/midias/traducoes/audios/123_teste%20som.mp3"
    assert extrair_caminho_blob(url, "midias") == "traducoes/audios/123_teste som.mp3"
    assert extrair_caminho_blob(url) == "traducoes/audios/123_teste som.mp3"


def test_extrair_caminho_blob_gcs_public_url():
    url = "https://storage.googleapis.com/meu-bucket.appspot.com/traducoes/audios/123_teste%20som.mp3"
    assert extrair_caminho_blob(url, "meu-bucket.appspot.com") == "traducoes/audios/123_teste som.mp3"


def test_extrair_caminho_blob_firebase_download_url():
    url = "https://firebasestorage.googleapis.com/v0/b/meu-bucket.appspot.com/o/fotos%2F123_foto.jpg?alt=media&token=abc"
    assert extrair_caminho_blob(url, "meu-bucket.appspot.com") == "fotos/123_foto.jpg"


def test_validar_arquivo_midia_por_categoria():
    audio_fake = MagicMock()
    audio_fake.filename = "voz.mp3"
    audio_fake.content_type = "audio/mpeg"
    audio_fake.stream = BytesIO(b"audio")

    ext, erro = validar_arquivo_midia(audio_fake, categoria="audio")
    assert ext == "mp3"
    assert erro is None

    ext_err, erro_cat = validar_arquivo_midia(audio_fake, categoria="imagem")
    assert ext_err is None
    assert "não é permitida para imagem" in erro_cat


@patch('app.services.StorageService.requests.post')
def test_storage_service_upload_com_chave_jwt(mock_post, monkeypatch):
    monkeypatch.setenv("SUPABASE_URL", "https://xyz.supabase.co/")
    monkeypatch.setenv("SUPABASE_SERVICE_ROLE_KEY", "eyJhbGciOiJIUzI1NiJ9.teste")
    monkeypatch.setenv("SUPABASE_STORAGE_BUCKET", "midias")

    mock_resp = MagicMock(ok=True, status_code=200)
    mock_post.return_value = mock_resp

    url = StorageService.upload_arquivo(BytesIO(b"abc"), "fotos/123 foto.jpg", "image/jpeg")

    assert url == "https://xyz.supabase.co/storage/v1/object/public/midias/fotos/123%20foto.jpg"
    mock_post.assert_called_once()
    kwargs = mock_post.call_args.kwargs
    assert kwargs["headers"]["apikey"] == "eyJhbGciOiJIUzI1NiJ9.teste"
    assert kwargs["headers"]["Authorization"] == "Bearer eyJhbGciOiJIUzI1NiJ9.teste"
    assert kwargs["headers"]["Content-Type"] == "image/jpeg"
    assert kwargs["data"] == b"abc"


@patch('app.services.StorageService.requests.post')
def test_storage_service_upload_com_chave_sb_secret(mock_post, monkeypatch):
    monkeypatch.setenv("SUPABASE_URL", "https://xyz.supabase.co")
    monkeypatch.setenv("SUPABASE_SERVICE_ROLE_KEY", "sb_secret_minhachave")
    monkeypatch.setenv("SUPABASE_STORAGE_BUCKET", "midias")

    mock_post.return_value = MagicMock(ok=True, status_code=200)

    url = StorageService.upload_arquivo(BytesIO(b"xyz"), "traducoes/audios/som.mp3", "audio/mpeg")

    assert url == "https://xyz.supabase.co/storage/v1/object/public/midias/traducoes/audios/som.mp3"
    headers = mock_post.call_args.kwargs["headers"]
    assert headers["apikey"] == "sb_secret_minhachave"
    assert "Authorization" not in headers


@patch('app.services.StorageService.requests.delete')
def test_storage_service_excluir_por_url(mock_delete, monkeypatch):
    monkeypatch.setenv("SUPABASE_URL", "https://xyz.supabase.co")
    monkeypatch.setenv("SUPABASE_SERVICE_ROLE_KEY", "sb_secret_minhachave")
    monkeypatch.setenv("SUPABASE_STORAGE_BUCKET", "midias")

    mock_delete.return_value = MagicMock(ok=True, status_code=200)

    ok = StorageService.excluir_por_url(
        "https://xyz.supabase.co/storage/v1/object/public/midias/traducoes/videos/demo.mp4"
    )

    assert ok is True
    mock_delete.assert_called_once()
    assert mock_delete.call_args.args[0] == "https://xyz.supabase.co/storage/v1/object/midias"
    assert mock_delete.call_args.kwargs["json"] == {"prefixes": ["traducoes/videos/demo.mp4"]}


def test_storage_service_erro_sem_configuracao(monkeypatch):
    monkeypatch.delenv("SUPABASE_URL", raising=False)
    monkeypatch.delenv("SUPABASE_SERVICE_ROLE_KEY", raising=False)
    monkeypatch.delenv("SUPABASE_SECRET_KEY", raising=False)
    monkeypatch.delenv("SUPABASE_STORAGE_BUCKET", raising=False)

    with pytest.raises(RuntimeError, match="Configuração do Supabase Storage ausente"):
        StorageService.upload_arquivo(BytesIO(b"abc"), "fotos/teste.jpg", "image/jpeg")
