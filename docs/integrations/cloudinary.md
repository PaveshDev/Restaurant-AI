# Cloudinary menu and brand images

Keep CLOUDINARY_CLOUD_NAME, CLOUDINARY_API_KEY and CLOUDINARY_API_SECRET in the root .env on a local machine or in the API service's secret store on a server. Docker Compose passes them only to the backend. Restart the API after changing credentials. The browser receives public image URLs only. Never publish the .env file or embed credentials in a frontend build.

## Adding photos

Owners and managers can open **Menu**, select a generated photo or upload a JPEG, PNG or WebP up to 8 MB. Use **Change photo** and **Save photo** for an existing dish. For a restaurant logo, use **Overview** and **Save Profile**. Uploading a file sends it immediately to Cloudinary and returns its public URL. Clearing the selection or cancelling a form leaves the uploaded file in storage. Review unused files separately.

The API signs requests on the server and stores uploaded photos under restaurantai/restaurants/{tenant}/{asset}. The guest menu, AI dish cards, waiter order entry, cart and menu administration use the saved dish URL. The browser asks Cloudinary for a smaller rendition and can fall back to the original if that rendition is unavailable. Private QR, wallet and referral links must never be uploaded as public photos.

## Publishing the shared library

The initial collection uses the Cloudinary product environment labelled Test. Public identifiers include a digest of the file. The publisher disables overwrites, retries failed requests and checks optimized delivery before replacing the public manifest.

From the repository root with a Python environment containing cloudinary, httpx and python-dotenv, run the following.

```powershell
python scripts/development/publish-menu-images.py
```

The [source images and prompts](../../assets/menu/prompts.md) stay outside the frontend bundle. The [public manifest](../../frontend/src/menu-images.json) lists the CDN URLs. Rebuild the frontend after changing it. When moving between Cloudinary environments, update the development seed URLs and explicitly migrate existing photo URLs in each intended database. Changing credentials alone does not move media. Review the generated images with each restaurant for dish accuracy before using them on a live menu.

