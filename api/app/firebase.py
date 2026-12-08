import firebase_admin
import os
import json
from dotenv import load_dotenv
from firebase_admin import credentials, firestore, storage

load_dotenv()
if os.getenv("FLASK_DEBUG") == "1":
    cred_json = os.environ.get("FIREBASE_KEY_JSON_HML")
    print("####### AMBIENTE DE DESENVOLVIMENTO #######")
else:
    cred_json = os.environ.get("FIREBASE_KEY_JSON")

if not cred_json:
    raise RuntimeError("A variável FIREBASE_KEY_JSON não está definida!")

cred_dict = json.loads(cred_json)
cred_dict["private_key"] = cred_dict["private_key"].replace("\\n", "\n")
cred = credentials.Certificate(cred_dict)

storage_bucket = (os.getenv("FIREBASE_STORAGE_BUCKET") or "").strip()

if not firebase_admin._apps:
    options = {'storageBucket': storage_bucket} if storage_bucket else None
    firebase_admin.initialize_app(cred, options)

db = firestore.client()

bucket = storage.bucket() if storage_bucket else None

__all__ = ['db', 'bucket']
