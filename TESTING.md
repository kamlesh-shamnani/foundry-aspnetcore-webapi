# Testing the API

How to check that every endpoint works. All commands are for **Windows PowerShell**.

## Before you start

1. Start the API:

   ```powershell
   cd src\FoundryWebApi
   dotnet run
   ```

2. Wait for this line in the terminal:

   ```
   Foundry Local is ready at http://127.0.0.1:52495
   ```

   The first run downloads the model, so it can take a few minutes. Later runs are fast.

3. Leave this terminal open. Open a **second** PowerShell window for the tests below.

> **Why not `curl`?** In Windows PowerShell, `curl` is another name for `Invoke-WebRequest`,
> so options like `-H` and `-d` do not work. We use `Invoke-RestMethod`, and `curl.exe` only for streaming.

---

## Test 1: Which provider and model are in use?

```powershell
Invoke-RestMethod http://localhost:5214/api/ai-info
```

**Expected:** `provider` is `Local`, `endpoint` is `http://127.0.0.1:52495/v1`, and `model` shows the full model ID (longer than `qwen2.5-0.5b`).

---

## Test 2: One question, one answer

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/chat `
  -ContentType "application/json" `
  -Body '{"message":"What is an API? Answer in two sentences."}'
```

**Expected:** a `reply` with a short answer. The first answer can be slow while the model warms up.

---

## Test 3: Empty message is rejected

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/chat `
  -ContentType "application/json" `
  -Body '{"message":""}'
```

**Expected:** an error **400 Bad Request** with `Message is required.` This shows the API checks input before calling the model.

---

## Test 4: Streaming (answer arrives word by word)

`Invoke-RestMethod` waits for the full answer, so use `curl.exe` here.
Put the request in a file first. This avoids PowerShell quote problems:

```powershell
'{"message":"Write three tips for clean C# code."}' | Out-File -Encoding ascii stream.json

curl.exe -N -X POST http://localhost:5214/api/chat/stream `
  -H "Content-Type: application/json" `
  --data-binary "@stream.json"
```

**Expected:** the text appears bit by bit, not all at once.

---

## Test 5: Chat with history (the model remembers)

Both messages use the **same conversation id: `demo1`**. That is how the API knows they belong together.

**Step 1: tell the model your name**

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/conversations/demo1 `
  -ContentType "application/json" `
  -Body '{"message":"My name is Kamlesh and I work with C#."}'
```

**Example response:**

```
reply
-----
Nice to meet you, Kamlesh! C# is a great language. How can I help you today?
```

> **Hallucination example:** a small model may change what you said, for example
> *"Kamlesh works with .NET Framework."* (you said C#, not .NET Framework).
> This is the model's mistake, not a problem in the code.

**Step 2: ask about it, with the SAME id `demo1`**

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/conversations/demo1 `
  -ContentType "application/json" `
  -Body '{"message":"What is my name and which language do I use?"}'
```

**Expected:** the answer mentions **Kamlesh** and **C#**, for example:

```
reply
-----
Your name is Kamlesh and you use C#.
```

> **Important:** if you use a different id in Step 2 (for example `demo2`), the model will
> **not** know your name. A different id starts a new, empty conversation. That is Test 6.

> Small local models sometimes get this wrong even with the right id. If it fails,
> look at the history below to check that both messages were sent, then try once more.

**Step 3: see the history that was sent to the model**

```powershell
Invoke-RestMethod http://localhost:5214/api/conversations/demo1 | Format-Table
```

**Expected:** 5 rows:

```
role      text
----      ----
system    You are a helpful assistant. Answer in simple, plain English. If you do not know...
user      My name is Kamlesh and I work with C#.
assistant Nice to meet you, Kamlesh! ...
user      What is my name and which language do I use?
assistant Your name is Kamlesh and you use C#.
```

This is the key idea: **the model itself remembers nothing**. The API sends the whole history every time.

**Step 4: delete the conversation**

```powershell
Invoke-RestMethod -Method Delete -Uri http://localhost:5214/api/conversations/demo1
```

**Expected:** no output (204 No Content). Running the same delete again gives **404 Not Found**.

---

## Test 6: A new conversation starts empty

This test **uses a different id on purpose: `demo2`**. It has no history, so the model should **not** know your name.

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/conversations/demo2 `
  -ContentType "application/json" `
  -Body '{"message":"What is my name?"}'
```

**Expected:** the model says it does not know, for example:

```
reply
-----
I'm sorry, but I don't know your name. You have not told me in this conversation.
```

> **Hallucination example:** a small model may invent an answer instead, for example
> *"Your name is simply 'My Name'."* This is called **hallucination**: the model gives a
> confident answer that is not true.
>
> The test still passes, because the model did not know your **real** name.
>
> The system prompt in `Services/ConversationStore.cs` tells the model:
> *"If you do not know something, say that you do not know. Do not guess."*
> This reduces hallucination, but very small models do not always follow it.
> Bigger models (for example in Azure Foundry) follow it much better.

---

## Other ways to test

- **VS Code:** install the "REST Client" extension, open `src/FoundryWebApi/FoundryWebApi.http`, and click **Send Request** above each request.
- **Visual Studio 2022 or later:** open the same `.http` file and click the green arrow next to each request.

---

## Checklist

| # | Test | Works? |
|---|---|---|
| 1 | `/api/ai-info` shows Local and a model ID | |
| 2 | `/api/chat` returns an answer | |
| 3 | Empty message returns 400 | |
| 4 | `/api/chat/stream` shows text bit by bit | |
| 5 | Same id (`demo1`): conversation remembers name and language | |
| 6 | Different id (`demo2`): conversation does not remember | |

---

## If something goes wrong

| Problem | What to do |
|---|---|
| `Unable to connect to the remote server` | The API is not running, or still starting. Check the first terminal for `Foundry Local is ready`. |
| Error that port **52495** is in use | Change `AI:Local:WebUrl` in `appsettings.json` to another port, for example `http://127.0.0.1:52600`. |
| Error that port **5214** is in use | Change `applicationUrl` in `Properties/launchSettings.json`, and use the new port in the tests. |
| `Model '...' was not found in the Foundry Local catalog` | Check `AI:Local:ModelAlias` in `appsettings.json` for spelling. |
| Model download stops or is very slow | Check your internet connection and run `dotnet run` again. Finished downloads are not repeated. |
| **500 Internal Server Error** | Look at the first terminal. The full error is shown there. |
| Answers are short or a bit wrong | Normal for a small local model. Azure Foundry models give better answers. |
| Model does not remember your name | Check that both requests use the **same** conversation id. |
