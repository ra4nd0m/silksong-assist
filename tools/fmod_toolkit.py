"""Stand-in for UnityPy's optional audio converter.

UnityPy imports `fmod_toolkit` at module level, which pulls in FMOD's native
library. The icon extractor only ever decodes sprites, so this stub keeps the
audio path (and FMOD) out of the packaged executable instead of shipping a
proprietary binary next to Team Cherry's assets.
"""


def raw_to_wav(*args, **kwargs):
    raise NotImplementedError("audio export is not supported by the icon extractor")
