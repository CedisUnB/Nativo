import unittest
from unittest.mock import MagicMock, patch
from flask import Flask
from app.routes.DiscursoRoute import bp
from app.services.DiscursoService import DiscursoService

class TestDiscursoRoute(unittest.TestCase):
    def setUp(self):
        self.app = Flask(__name__)
        self.app.register_blueprint(bp)
        self.client = self.app.test_client()

    @patch("app.routes.DiscursoRoute.DiscursoService")
    def test_buscar_discurso_sucesso(self, mock_service):
        mock_resultado = {
            "categoria": "Saudações",
            "discurso": "Eu cheguei",
            "traducao": [
                {
                    "texto": "õn cuk o a jem"
                }
            ]
        }
        mock_service.buscar_discurso_e_traducao_por_texto.return_value = (mock_resultado, None)

        response = self.client.post("/discurso/buscar", json={"texto": "Eu cheguei"})

        self.assertEqual(response.status_code, 200)
        self.assertEqual(response.get_json(), mock_resultado)

    @patch("app.routes.DiscursoRoute.DiscursoService")
    def test_buscar_discurso_nao_encontrado(self, mock_service):
        mock_service.buscar_discurso_e_traducao_por_texto.return_value = (None, "Discurso não encontrado")

        response = self.client.post("/discurso/buscar", json={"texto": "Desconhecido"})

        self.assertEqual(response.status_code, 404)
        self.assertEqual(response.get_json(), {"erro": "Discurso não encontrado"})

    def test_buscar_discurso_faltando_texto(self):
        response = self.client.post("/discurso/buscar", json={"idioma": "portugues"})
        self.assertEqual(response.status_code, 400)
        self.assertEqual(response.get_json(), {"erro": "Campo 'texto' é obrigatório no corpo da requisição."})

    @patch("app.services.DiscursoService.db")
    def test_busca_discurso_nas_traducoes_retorna_id_da_traducao(self, mock_db):
        traducao_doc = MagicMock()
        traducao_doc.id = "trad-123"
        traducao_doc.to_dict.return_value = {
            "texto": "ajo",
            "discurso_id": "disc-456",
            "imagem_url": None,
            "video_url": None,
            "audio_url": None,
        }

        discurso_doc = MagicMock()
        discurso_doc.exists = True
        discurso_doc.to_dict.return_value = {
            "texto": "bom dia",
            "discurso_categoria": "saudacoes",
        }

        mock_trad_collection = MagicMock()
        mock_trad_collection.where.return_value.stream.return_value = iter([traducao_doc])

        mock_disc_collection = MagicMock()
        mock_disc_collection.document.return_value.get.return_value = discurso_doc

        def collection_side_effect(nome):
            return mock_trad_collection if nome == "traducao" else mock_disc_collection

        mock_db.collection.side_effect = collection_side_effect

        resultado = DiscursoService.busca_discurso_nas_traducoes("ajo", None)

        self.assertIsNotNone(resultado)
        self.assertEqual(resultado["traducao_id"], "trad-123")
        self.assertEqual(resultado["traducao"][0]["id"], "trad-123")
        self.assertEqual(resultado["traducao"][0]["texto"], "bom dia")