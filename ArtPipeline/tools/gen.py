"""Monster Tower art generator for the local ComfyUI (Qwen-Image 2512 + Lightning).
The ComfyUI queue is shared with other projects: we only submit when it is empty, one job at a time,
and never clear or interrupt it."""
import json, os, sys, time, urllib.request, uuid, random
HOST = "http://127.0.0.1:8188"
RAW = os.path.join(os.path.dirname(__file__), "..", "raw")
NEG = ("realistic, photograph, fur, hair strands, fuzzy, text, letters, watermark, logo, signature, frame, border, "
       "noisy texture, grainy, blurry, dark, horror, scary, creepy, extra limbs, cropped, cut off")

def api(path, data=None):
    req = urllib.request.Request(HOST + path, data=json.dumps(data).encode() if data else None,
                                 headers={"Content-Type": "application/json"})
    return json.load(urllib.request.urlopen(req, timeout=60))

def wait_idle():
    while True:
        q = api("/queue")
        if not q["queue_running"] and not q["queue_pending"]:
            return
        time.sleep(10)

def run(graph, out_name):
    wait_idle()
    pid = api("/prompt", {"prompt": graph, "client_id": "monster-tower"})["prompt_id"]
    while True:
        h = api("/history/" + pid)
        if pid in h and h[pid].get("outputs"):
            img = next(o["images"][0] for o in h[pid]["outputs"].values() if "images" in o)
            url = f"{HOST}/view?filename={urllib.parse.quote(img['filename'])}&subfolder={img['subfolder']}&type={img['type']}"
            os.makedirs(RAW, exist_ok=True)
            urllib.request.urlretrieve(url, os.path.join(RAW, out_name + ".png"))
            return
        if pid in h and h[pid].get("status", {}).get("status_str") == "error":
            raise RuntimeError(json.dumps(h[pid]["status"])[:800])
        time.sleep(2)

import urllib.parse
def base(lora, steps):
    return {
        "1": {"class_type": "UnetLoaderGGUF", "inputs": {"unet_name": None}},
        "2": {"class_type": "LoraLoaderModelOnly", "inputs": {"model": ["1", 0], "lora_name": lora, "strength_model": 1.0}},
        "3": {"class_type": "ModelSamplingAuraFlow", "inputs": {"model": ["2", 0], "shift": 3.1}},
        "4": {"class_type": "CLIPLoader", "inputs": {"clip_name": "qwen_2.5_vl_7b_fp8_scaled.safetensors", "type": "qwen_image"}},
        "5": {"class_type": "VAELoader", "inputs": {"vae_name": "qwen_image_vae.safetensors"}},
    }

def t2i(name, prompt, w=1328, h=1328, seed=None):
    g = base("Qwen-Image-2512-Lightning-8steps-V1.0-bf16.safetensors", 8)
    g["1"]["inputs"]["unet_name"] = "qwen-image-2512-Q4_K_S.gguf"
    g.update({
        "6": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["4", 0], "text": prompt}},
        "7": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["4", 0], "text": NEG}},
        "8": {"class_type": "EmptySD3LatentImage", "inputs": {"width": w, "height": h, "batch_size": 1}},
        "9": {"class_type": "KSampler", "inputs": {"model": ["3", 0], "seed": seed if seed is not None else random.randrange(1 << 40),
              "steps": 8, "cfg": 1.0, "sampler_name": "euler", "scheduler": "simple",
              "positive": ["6", 0], "negative": ["7", 0], "latent_image": ["8", 0], "denoise": 1.0}},
        "10": {"class_type": "VAEDecode", "inputs": {"samples": ["9", 0], "vae": ["5", 0]}},
        "11": {"class_type": "SaveImage", "inputs": {"images": ["10", 0], "filename_prefix": "monstertower/" + name}},
    })
    run(g, name)

def upload(path):
    import mimetypes
    b = "----mt" + uuid.uuid4().hex
    data = open(path, "rb").read()
    fn = "mt_" + os.path.basename(path)
    body = (f"--{b}\r\nContent-Disposition: form-data; name=\"image\"; filename=\"{fn}\"\r\nContent-Type: image/png\r\n\r\n").encode() + data + \
           f"\r\n--{b}\r\nContent-Disposition: form-data; name=\"overwrite\"\r\n\r\ntrue\r\n--{b}--\r\n".encode()
    req = urllib.request.Request(HOST + "/upload/image", data=body, headers={"Content-Type": f"multipart/form-data; boundary={b}"})
    return json.load(urllib.request.urlopen(req))["name"]

def edit(name, src, prompt, seed=None):
    """Same character/object, changed as the prompt says (Qwen-Image-Edit 2511, 8 steps)."""
    fn = upload(os.path.join(RAW, src + ".png"))
    g = base("Qwen-Image-Edit-2511-Lightning-8steps-V1.0-bf16.safetensors", 8)
    g["1"]["inputs"]["unet_name"] = "qwen-image-edit-2511-Q4_K_S.gguf"
    g.update({
        "20": {"class_type": "LoadImage", "inputs": {"image": fn}},
        "21": {"class_type": "ImageScaleToTotalPixels", "inputs": {"image": ["20", 0], "upscale_method": "lanczos", "megapixels": 1.0, "resolution_steps": 16}},
        "6": {"class_type": "TextEncodeQwenImageEditPlus", "inputs": {"clip": ["4", 0], "prompt": prompt, "vae": ["5", 0], "image1": ["21", 0]}},
        "7": {"class_type": "TextEncodeQwenImageEditPlus", "inputs": {"clip": ["4", 0], "prompt": "", "vae": ["5", 0], "image1": ["21", 0]}},
        "8": {"class_type": "VAEEncode", "inputs": {"pixels": ["21", 0], "vae": ["5", 0]}},
        "9": {"class_type": "KSampler", "inputs": {"model": ["3", 0], "seed": seed if seed is not None else random.randrange(1 << 40),
              "steps": 8, "cfg": 1.0, "sampler_name": "euler", "scheduler": "simple",
              "positive": ["6", 0], "negative": ["7", 0], "latent_image": ["8", 0], "denoise": 1.0}},
        "10": {"class_type": "VAEDecode", "inputs": {"samples": ["9", 0], "vae": ["5", 0]}},
        "11": {"class_type": "SaveImage", "inputs": {"images": ["10", 0], "filename_prefix": "monstertower/" + name}},
    })
    run(g, name)

STYLE = ("cute stylized 3D cartoon mobile game asset, chunky rounded toy shapes, soft clay-and-vinyl material, "
         "soft studio lighting with gentle shading, bright cheerful saturated colours, clean simple readable forms, "
         "premium casual game art, high detail, sharp edges")
SPRITE = "single object centered, full object visible with margin, isolated on a plain flat pure white background, no shadow on the ground"

if __name__ == "__main__":
    jobs = json.load(open(sys.argv[1], encoding="utf-8"))
    only = set(sys.argv[2:])
    for j in jobs:
        if only and j["name"] not in only: continue
        if os.path.exists(os.path.join(RAW, j["name"] + ".png")) and not only: continue
        t = time.time()
        if j.get("src"): edit(j["name"], j["src"], j["prompt"], j.get("seed"))
        else:
            p = j["prompt"] + ". " + (SPRITE + ". " if j.get("sprite", True) else "") + STYLE
            t2i(j["name"], p, j.get("w", 1328), j.get("h", 1328), j.get("seed"))
        print(f"{j['name']}  {time.time()-t:.0f}s", flush=True)
