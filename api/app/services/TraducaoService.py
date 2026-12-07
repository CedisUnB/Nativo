from app.firebase import db
import os
from openai import OpenAI

class TraducaoService:

    @staticmethod
    def buscar(traducao_id):
        traducao_doc = db.collection("traducao").document(traducao_id).get()
        if not traducao_doc.exists:
            return None
        return {"id": traducao_doc.id, **traducao_doc.to_dict()}

    @staticmethod
    def atualizar(traducao_id, dados_traducao):
        try:
            traducao_ref = db.collection("traducao").document(traducao_id)
            traducao_ref.update(dados_traducao)
            return {"id": traducao_id, **dados_traducao}, None
        except Exception as e:
            return None, f"Erro ao atualizar tradução: {str(e)}"

    @staticmethod 
    def traduzir_com_ia(traducao_id, texto):
        client = OpenAI(
            api_key=os.getenv("OPENAI_API_KEY")
        )

        traducao = TraducaoService.buscar(traducao_id)

        if not traducao:
            return None

        prompt = f"""
            Você é um tradutor de português para uma língua indígena.

            Utilize somente as informações fornecidas no conhecimento linguístico.
            Não invente palavras ou traduções.

            Conhecimento linguístico:

            Português:
            {traducao.get('portugues')}

            Tradução na língua indígena:
            {traducao.get('traducao')}

            Categoria:
            {traducao.get('categoria')}

            Idioma:
            {traducao.get('idiomaDiscurso')}

            Texto que deve ser traduzido:
            {texto}

            Retorne somente a tradução.
        """

        response = client.responses.create(
            model="gpt-5-mini",
            input=prompt
        )

        return {
            "texto": texto,
            "traducao": response.output_text
        }