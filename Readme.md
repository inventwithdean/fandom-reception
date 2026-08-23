## Agentic Fandom Receptionist: Next-Gen Autonomous Game NPCs
![](poster.png)

An end-to-end, multimodal autonomous agent pipeline integrated into **Unity**. By pairing local, quantized TTS and ASR models with cloud-based reasoning and real-time autonomous web scraping, this architecture enables game NPCs to browser the internet, look up lore, auto-refactor their own data extraction pipelines, and converse naturally in real time.

YouTube Demo: https://youtu.be/IEWvGnK8H3Y

## The Paradigm Shift: Agentic Entertainment

The multibillion-dollar interactive entertainment industry is moving away from static, tree-based dialogue toward fully agentic entertainment.

Traditional NPCs rely on scripted branches that break immersion the moment a player steps outside prewritten bounds. This project demonstrates how game developers can elevate NPCs into autonomous capable of:

- **Active Grounding**: Dynamically querying live fandom wikis to answer arbitrary lore questions.
- **Asynchronous Refactoring/Self-Healing**: Monitoring scraper performance and dispatching background refactoring tasks to fix broken selectors or schema changes on the fly.
- **Zero Lag Multimodal Immersion**: Maintaining realtime conversation via local ASR/TTS capable of running on avg. gaming laptops and dynamic texture updates on in-game props (e.g., TV Screen).

![architecture_diagram](./architecture.png)

## Quickstart & Setup Guide

### 1. Prerequisites
- **NVIDIA GPU**: With at least 4 GB VRAM (ASR/TTS consumes ~2.5 GB) as audio.cpp uses CUDA. Vulkan backend will be added later, so it works on AMD, NVIDIA and Intel GPUs.
- **Bright Data Account**: From [BrightData](https://brightdata.com). To get the API key. Remember to create a collector with the provided parser code. As you won't be able to use my collector_id as custom scrapers are private to their accounts.
- **DeepSeek API Key**: From the [DeepSeek Platform](https://platform.deepseek.com/usage). This project uses their latest DeepSeek V4 Flash model.

### 2. Configure Local Audio Inference (audio.cpp)

Get the latest cuda-balance release of audio.cpp from their releases section for Windows: https://github.com/0xShug0/audio.cpp/releases/tag/release-0.6.1

Extract it and go inside the folder.

Download the Q8 models from their official account from HuggingFace:

- **Nemotron ASR 3.5**: https://huggingface.co/audio-cpp/audio.cpp-gguf/tree/main/Nemotron-3.5-ASR-Streaming-0.6B-GGUF
- **OmniVoice**: https://huggingface.co/audio-cpp/audio.cpp-gguf/tree/main/OmniVoice-GGUF

Run the models, config files are included with this repo:

In a terminal window:
```
.\audiocpp_server.exe --config .\omnivoice.json
```
In another terminal window:
```
.\audiocpp_server.exe --config .\nemotron.json
```

These will use Port 8080 and 8081. OmniVoice will use `emily.wav` for voice cloning. So make sure to put `emily.wav` inside the extracted audio.cpp folder.

### 3. Configure Game Environment Variables
Download the game build from the [Releases](https://github.com/inventwithdean/fandom-reception/releases/tag/v0.1.0) section. In the root game directory, create a .env file:

```
DEEPSEEK_API_KEY=sk-your-deepseek-api-key

BRIGHTDATA_API_KEY=your-brightdata-api-key
BRIGHTDATA_COLLECTOR_ID=c_your_collector_id
BRIGHTDATA_ZONE_NAME=brightdata_serp_zone
```

### 4. Launch
1. Verify both audio.cpp servers are running.
2. Launch `ScrapeVerseTV.exe`
3. Press and Hold V to speak into your microphone. Release to complete your query and trigger the agent.

---

## Model Stack & Open Source Licenses

Model | Used For | On Device | License
| --- | --- | --- | ---
DeepSeek V4 Flash | Agent | ❌ | [MIT](https://choosealicense.com/licenses/mit/)
Nemotron ASR 3.5 | STT | ✅ | [OpenMDW-1.1](https://openmdw.ai/license/1-1/)
OmniVoice | TTS | ✅ | [CC-BY-NC](https://creativecommons.org/licenses/by-nc/4.0/deed.en)

audio.cpp is licensed under [Apache 2.0](https://github.com/0xShug0/audio.cpp/blob/main/LICENSE)

## Operational Cost Breakdown

| Service | Pipeline Task | Pricing Metric | Estimated Cost Per Day*
| -- | -- | -- | -- 
DeepSeek V4 Flash | Reasoning, Agentic Conversation | $0.44/1M Input Tokens<br>$1.32/1M Output Tokens* | ~ **$0.45** <br>(~1M input tokens + ~50k output tokens)
BrightData Scraper Studio | Custom Scraping | **$1.50**/1K page loads | ~**$0.18** (~130 searches)
BrightData SerpAPI | Web Search | **$1.50**/1K requests | ~**$0.15** (~100 wiki page scrapes)
Nemotron ASR 3.5 | Speech To Text | $0 (On Device) | **$0.00**
OmniVoice | Text To Speech | $0 (On Device) | **$0.00**
Total Daily Cost | Full Interactive Agent Pipeline | Pay-As-You-Go | ~**$0.80**/Day

- Estimated Cost Per Day assumes usage of the services for ~6 hours.
- Using DeepSeek API pricing at their peak hours. Off-peak hours are even cheaper.
- BrightData's Pay As You Go tier is used.

Sources:
1. https://api-docs.deepseek.com/quick_start/pricing/
2. https://brightdata.com/pricing/web-scraper/studio
3. https://brightdata.com/pricing/serp

## Future vision: The Era of Living Game Worlds

The convergence of low latency local edge models, autonomous agent orchestration, and realtime data access marks the beginning of a fundamental paradigm shift in video games.

The Next-Gen NPC Lifecycle would contain (most probably):
1. **Local ASR, and TTS models**: They are already very capable and efficient, hence production ready for getting used in games. Native C++ libraries like [ggml](https://github.com/ggml-org/ggml) and things like [audio.cpp](https://github.com/0xShug0/audio.cpp) which are built on top of ggml can be natively embedded in Game Engines, like Unreal Engine, as it uses C++.
2. **Local Agentic LLMs** are getting improved as well, and they can be finetuned for specific game tasks, and could pack in as little as **2 billion** parameters, which would use just **1 GB VRAM** at **Q4** quantization. For instance, [Liquid AI](https://www.liquid.ai/) is heavily focused on SLMs right now.
3. **Cross Platform Hardware Acceleration**: Vulkan is heavily used as a graphics backend for rendering, but recently it is competing with both CUDA and ROCm for edge inference as it supports almost every GPU, while CUDA is locked with NVIDIA and ROCm is locked with AMD GPUs. For example, ggml has a Vulkan backend, hence the engines built on top of it like llama.cpp.
4. **Multimodality, Long Term Memory & Spatial Perception**: Integrating low-param Vision models will allow NPCs to actually interpret and act according to what's literally in front of them, and vector search engines along with graph databases would act as the hippocampus (which stores long-term memopries and spatial maps in the human brain). In game engines, we have the advantage of line tracing the environment directly as well, so that's an insane thing to combine with actual vision when needed.
5. **Access to the structured real-world data**: BrightData enables us to create custom scrapers, and also edit the schema on demand when needed, that will enable agents to have access to the whole internet in structured format that is required for that specific game. 

Examples:
- a space station game having access to sites related to Space and Rockets, 
- a horror game that has a companion agent that helps solve mysteries which has access to all the horror historical and lore sites.

Possibilities are pretty much endless.

The ultimate goal of this architecture isn't just to make NPCs smarter, it is to make game worlds feel genuinely alive. By combining local, hardware agnostic inference with autonomous tool-calling, we are moving away from rigid pre-scriped dialogue trees. The future of gaming lies in dynamic, unscripted ecosystem (where a major timeline plays out, but individual interactions aren't scripted), where every playthrough is uniquely shaped by real, spontaneous interactions.
