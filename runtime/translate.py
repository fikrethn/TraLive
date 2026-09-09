"""Local-only JSON-lines worker. No network, arbitrary code loading or telemetry."""
import json
import os
import re
import sys
import unicodedata
from pathlib import Path

os.environ.setdefault("OMP_NUM_THREADS", "2")
import ctranslate2
import sentencepiece

sys.stdin.reconfigure(encoding="utf-8")
sys.stdout.reconfigure(encoding="utf-8")

def main():
    root = Path(sys.argv[1]).resolve(strict=True)
    metadata = json.loads((root / "metadata.json").read_text(encoding="utf-8"))
    engine = ctranslate2.Translator(str(root / "model"), device="cpu", compute_type="int8", inter_threads=1, intra_threads=2)
    prefix = metadata.get("target_prefix", "")
    if (root / "sentencepiece.model").exists():
        tokenizer = sentencepiece.SentencePieceProcessor(model_file=str(root / "sentencepiece.model"))
        encode = lambda text: tokenizer.encode(text, out_type=str)
        decode = lambda tokens: tokenizer.decode(tokens)
    else:
        from sacremoses import MosesTokenizer, MosesDetokenizer, MosesPunctNormalizer
        from subword_nmt.apply_bpe import BPE
        source = metadata["from_code"]
        target = metadata["to_code"]
        tok, detok = MosesTokenizer(source), MosesDetokenizer(target)
        normalize = MosesPunctNormalizer(source)
        with (root / "bpe.model").open(encoding="utf-8") as stream:
            bpe = BPE(stream)
        encode = lambda text: bpe.process_line(" ".join(tok.tokenize(normalize.normalize(text)))).split()
        decode = lambda tokens: detok.detokenize(" ".join(tokens).replace("@@ ", "").split())
    for line in sys.stdin:
        try:
            request = json.loads(line)
            text = request["text"]
            if not isinstance(text, str) or len(text) > 10000:
                raise ValueError("invalid input")
            # Keep adjacent subtitle lines and abbreviations in one context.
            # Bound unusually long input at word boundaries, never in a subword.
            batches, chunk = [], []
            for word in text.strip().split():
                proposed = chunk + [word]
                if chunk and len(encode(" ".join(proposed))) > 256:
                    batches.append(encode(" ".join(chunk)))
                    chunk = [word]
                else:
                    chunk = proposed
            if chunk:
                batches.append(encode(" ".join(chunk)))
            beam = {"Fast": 1, "Balanced": 3, "Quality": 5}.get(request.get("quality"), 3)
            results = engine.translate_batch(batches, target_prefix=[[prefix]] * len(batches) if prefix else None,
                beam_size=beam, max_input_length=0, max_decoding_length=512, replace_unknowns=True)
            outputs = []
            for result in results:
                tokens = result.hypotheses[0]
                if prefix and tokens and tokens[0] == prefix:
                    tokens = tokens[1:]
                outputs.append(decode(tokens))
            output = unicodedata.normalize("NFC", " ".join(outputs))
            output = re.sub(r"\s+([,.;:!?])", r"\1", output)
            print(json.dumps({"text": output}, ensure_ascii=False), flush=True)
        except Exception:
            print(json.dumps({"error": "LocalTranslationFailed"}), flush=True)

if __name__ == "__main__":
    try:
        main()
    except Exception:
        print(json.dumps({"error": "ModelLoadFailed"}), flush=True)
        sys.exit(1)
