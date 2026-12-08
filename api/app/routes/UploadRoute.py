from flask import Blueprint, request, jsonify
from app.services.StorageService import StorageService
from app.middlewares.autenticar_jwt import autenticar_jwt
from app.helpers.midia_validator import validar_arquivo_midia
import uuid

bp = Blueprint('upload', __name__)

@bp.route('/upload_midia', methods=['POST'])
@autenticar_jwt
def upload_midia():
    if 'file' not in request.files:
        return jsonify({"erro": "Nenhum arquivo enviado"}), 400
        
    file = request.files['file']
    pasta_destino = request.form.get('pasta', 'geral')
    
    pastas_permitidas = ['traducoes', 'perfis', 'comunidade']
    if pasta_destino not in pastas_permitidas:
        return jsonify({"erro": f"A pasta '{pasta_destino}' não é permitida"}), 400

    extensao, erro = validar_arquivo_midia(file, categoria="qualquer")
    if erro:
        return jsonify({"erro": erro}), 400

    try:
        nome_unico = f"{uuid.uuid4()}.{extensao}"
        caminho_destino = f"{pasta_destino}/{nome_unico}"
        public_url = StorageService.upload_arquivo(
            file.stream,
            caminho_destino,
            content_type=file.content_type,
        )
        
        return jsonify({
            "mensagem": "Upload concluído com sucesso", 
            "url": public_url
        }), 200
        
    except Exception as e:
        return jsonify({"erro": str(e)}), 500