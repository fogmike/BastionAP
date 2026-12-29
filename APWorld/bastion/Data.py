# apdata.json is read once, here, and shared by the rest of the APWorld.
# pkgutil works both from a folder and from inside a packaged .apworld.
import hashlib
import json
import pkgutil

_raw = pkgutil.get_data(__name__, "apdata.json")

APDATA = json.loads(_raw)

# The mod compares this with its own copy, so line endings and a byte order mark are ignored.
APDATA_HASH = hashlib.sha256(_raw.removeprefix(b"\xef\xbb\xbf").replace(b"\r", b"")).hexdigest()
