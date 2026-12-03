import os
import time
import urllib.error
import urllib.request


def verify_release_cors(url: str, origin: str) -> None:
    """Verify the release manifest's CORS preflight and response."""
    preflight = urllib.request.Request(url, method="OPTIONS", headers={
        "Origin": origin,
        "Access-Control-Request-Method": "GET",
        "Access-Control-Request-Headers": "cache-control,pragma",
    })
    for attempt in range(10):
        try:
            with urllib.request.urlopen(preflight, timeout=30) as response:
                allowed = response.headers.get("Access-Control-Allow-Origin")
                if allowed not in (origin, "*"):
                    raise RuntimeError("Blob storage did not allow the site origin.")
                methods = [method.strip() for method in response.headers.get(
                    "Access-Control-Allow-Methods", "").upper().split(",")]
                headers = [header.strip().lower() for header in response.headers.get(
                    "Access-Control-Allow-Headers", "").split(",")]
                if "GET" not in methods or not all(
                    header in headers or "*" in headers for header in ("cache-control", "pragma")
                ):
                    raise RuntimeError("Blob storage did not allow the required CORS request.")
            break
        except urllib.error.HTTPError as error:
            if error.code != 403 or attempt == 9:
                raise
            print(f"CORS preflight returned HTTP 403; retrying ({attempt + 1}/9).", flush=True)
            time.sleep(5)

    request = urllib.request.Request(url, headers={
        "Origin": origin, "Cache-Control": "no-cache", "Pragma": "no-cache",
    })
    with urllib.request.urlopen(request, timeout=30) as response:
        if response.headers.get("Access-Control-Allow-Origin") not in (origin, "*"):
            raise RuntimeError("The manifest response did not allow the site origin.")


if __name__ == "__main__":
    url = "https://{}.blob.core.windows.net/{}/latest.json".format(
        os.environ["STORAGE_ACCOUNT"], os.environ["STORAGE_CONTAINER"])
    verify_release_cors(url, os.environ["SITE_ORIGIN"])
