# support-assistant-dotnet

An ASP.NET Core API that answers customer questions from your own documents. Every answer comes with the sentence it is based on. When the documents do not hold the answer, it says so.

It runs on your own machine with a free local model, so no text leaves it. It also works with OpenAI and services that offer the same API.

## Results

32 questions about an invented shop, run once, with the small local model `qwen3:4b`:

| Questions | Result |
|---|---|
| 22 with an answer in the documents | **21 right**, 1 wrong, 0 refused by mistake |
| 10 without an answer in the documents | **9 refused**, 1 answered |

Median time was 6.5 seconds per question on a laptop with a 4 GB graphics card.

The two misses:

- *"I paid with a gift card. How will I be refunded?"* The answer was right, but the quote came from the wrong document. A quote that exists is not always a quote that proves the answer.
- *"Do you deliver to Germany on Sundays with a drone?"* It said no and listed the countries from the delivery page. I had marked this question as not answerable, so it counts as a miss.

I chose the settings with 10 other questions and did not change them after seeing this result. The full output is in [`docs/eval_test_qwen3-4b.txt`](docs/eval_test_qwen3-4b.txt). Six short documents are a small test. Measure again with your own documents and questions.

## Example

```
POST /ask   { "question": "Is delivery free if I order for 75 euros?" }

{
  "answered": true,
  "answer": "Yes, delivery is free for orders over 60 euros.",
  "sources": [ { "document": "Delivery", "quote": "Orders over 60 euros are delivered free of charge with standard delivery." } ]
}
```

## How a wrong answer is stopped

1. **Search first.** If no passage is close enough to the question, the model is not called at all.
2. **Proof before answer.** The model must copy the sentences that prove its answer before it writes the answer.
3. **Plain code checks the model.** A quote that is not in the documents is thrown away, and an answer without a real quote is refused. A number that is in neither the documents nor the question also means no answer. See [`AnswerCheck.cs`](src/SupportAssistant.Api/AnswerCheck.cs).
4. **Failures are refusals.** Broken output or a model that does not respond ends in "a colleague will help you", not in an error for the customer.

The `reason` field tells your staff why there was no answer.

## Run it

You need the .NET 10 SDK and [Ollama](https://ollama.com).

```
ollama pull qwen3:4b
ollama pull nomic-embed-text
dotnet test
dotnet run --project src/SupportAssistant.Api
```

Add a document with `POST /documents` (`title`, `text`), then ask with `POST /ask` (`question`). A document with the same title replaces the old one.

To measure it: `dotnet run -c Release --project eval/SupportAssistant.Eval`. Replace `docs` and `questions.json` with your own.

To use a hosted model, set `Ai:Provider` to `openai`, set `Ai:Endpoint`, `Ai:ChatModel` and `Ai:EmbeddingModel`, clear the two prefixes, and put the key in the `Ai__ApiKey` environment variable. I have not measured this option here.

## Before production

- There is no sign-in. Put both endpoints behind your own authentication, `/documents` above all.
- A search compares the question with every passage. That is fine for thousands of passages; use a vector index for far more.
- Choose `MinScore` again when you change the embedding model.

## The version for a website

This repository is the free core. The [Support Assistant Kit](https://aiconcepts2.gumroad.com/l/xbynqa) ($19, full C# source) adds a chat widget (one line of HTML), PDF, TXT and Markdown upload, an admin key, a rate limit per visitor, a list of the questions nobody could answer, and a setup guide.
