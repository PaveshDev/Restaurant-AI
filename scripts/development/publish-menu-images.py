"""Upload project menu photos and save only public, verified delivery URLs."""
from concurrent.futures import ThreadPoolExecutor
from hashlib import sha256
from pathlib import Path
import json
import os
import sys
import time
import cloudinary
import cloudinary.uploader
from dotenv import load_dotenv
import httpx

root = Path(__file__).resolve().parents[2]
load_dotenv(root / ".env")
cloud = os.environ["CLOUDINARY_CLOUD_NAME"]
cloudinary.config(cloud_name=cloud, api_key=os.environ["CLOUDINARY_API_KEY"],
                  api_secret=os.environ["CLOUDINARY_API_SECRET"], secure=True,
                  signature_algorithm="sha256")

collection = "lotus" if "--lotus" in sys.argv else "menu"

def publish(path):
    for attempt in range(4):
        try:
            return upload_and_verify(path)
        except Exception as error:
            print(path.stem, type(error).__name__, flush=True)
            if attempt == 3:
                raise
            time.sleep(2 ** attempt)

def upload_and_verify(path):
    digest = sha256(path.read_bytes()).hexdigest()[:16]
    key = f"restaurantai/{collection}/{path.stem}-{digest}"
    result = cloudinary.uploader.upload(str(path), resource_type="image",
        public_id=key, overwrite=False, timeout=75)
    url = result["secure_url"]
    if result["public_id"] != key or not url.startswith(f"https://res.cloudinary.com/{cloud}/image/upload/"):
        raise ValueError("Unexpected upload response")
    preview = url.replace("/upload/", "/upload/c_fill,w_256,h_256,f_auto,q_auto/")
    response = httpx.get(preview,timeout=40)
    response.raise_for_status()
    if not response.headers.get("content-type","").startswith("image/"):
        raise ValueError("Unexpected media type")
    print(path.stem, "verified", flush=True)
    return path.stem, url

if __name__ == "__main__":
    files = sorted((root/"assets"/collection).glob("*.png"))
    if not files:
        sys.exit("No menu assets found.")
    try:
        with ThreadPoolExecutor(max_workers=3) as pool:
            urls = dict(pool.map(publish, files))
    except Exception as error:
        sys.exit("Cloudinary publish failed: " + type(error).__name__)
    manifest = "features/lotus/photos.json" if collection == "lotus" else "menu-images.json"
    (root/"frontend/src"/manifest).write_text(json.dumps(urls, indent=2)+"\n", encoding="utf8")

