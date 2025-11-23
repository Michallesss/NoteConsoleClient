using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClientTest.Modules;
using ClientTest.Protocols;

namespace ClientTest
{
    class Program
    {
        static List<Note> localNotes = new List<Note>();
        static readonly object listLock = new object();
        static TcpClient client;

        static async Task Main(string[] args)
        {
            Console.WriteLine("Łączenie...");
            try
            {
                client = new TcpClient();
                await client.ConnectAsync("127.0.0.1", 8888);
                NetworkStream stream = client.GetStream();

                _ = ReceiveLoop(stream);

                Console.WriteLine("Gotowy. Komendy: 'new', 'list', 'edit [tytul]', 'exit'");

                while (true)
                {
                    Console.Write("> ");
                    string line = Console.ReadLine();
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    if (line == "exit") break;
                    else if (line == "new") await CreateNote(stream);
                    else if (line == "list") ShowList();
                    else if (line.StartsWith("edit ")) await EditNote(stream, line.Substring(5));
                    else if (line.StartsWith("delete ")) await DeleteNote(stream, line.Substring(7));
                }
            }
            catch (Exception ex) { Console.WriteLine($"Critical Error: {ex.Message}"); }
        }

        static async Task ReceiveLoop(NetworkStream stream)
        {
            try
            {
                while (true)
                {
                    var frame = await Protocol4P.ReadFrameAsync(stream);
                    if (frame == null) break;

                    switch (frame.Type)
                    {
                        case Protocol4P.TYPE_MSG:
                            Console.WriteLine($"\n[SERWER]: {frame.JsonPayload}");
                            break;

                        case Protocol4P.TYPE_NOTE:
                            var note = JsonSerializer.Deserialize<Note>(frame.JsonPayload);
                            if (note.Encrypted) note.Body = CryptoEngine.Decrypt(note.Body);

                            lock (listLock)
                            {
                                var existing = localNotes.FirstOrDefault(n => n.Title == note.Title);
                                if (existing != null) localNotes.Remove(existing);
                                localNotes.Add(note);
                            }
                            break;

                        case Protocol4P.TYPE_UPDATE: // 0x04
                            Console.ForegroundColor = ConsoleColor.Yellow;
                            Console.WriteLine("\n[ALERT] Serwer wymusza odświeżenie bazy danych...");
                            Console.ResetColor();

                            lock (listLock) { localNotes.Clear(); } 

                            await Protocol4P.SendFrameAsync(stream, Protocol4P.TYPE_REQ, "{}");
                            break;
                        case Protocol4P.TYPE_DELETE: // 0x06
                            var noteDel = JsonSerializer.Deserialize<Note>(frame.JsonPayload);
                            lock (listLock)
                            {
                                var toRemove = localNotes.FirstOrDefault(n => n.Title == noteDel.Title);
                                if (toRemove != null)
                                {
                                    localNotes.Remove(toRemove);
                                    // Console.WriteLine($"\n[SYNC] Usunięto notatkę: {noteDel.Title}");
                                }
                            }
                            break;
                    }
                }
            }
            catch { Console.WriteLine("Rozłączono."); }
        }

        static void ShowList()
        {
            lock (listLock)
            {
                Console.WriteLine($"\n--- Twoje Notatki ({localNotes.Count}) ---");
                foreach (var n in localNotes.OrderBy(x => x.Title))
                {
                    Console.WriteLine($"[{n.Version}] {n.Title} (Tagi: {string.Join(",", n.Tags)})");
                    Console.WriteLine($"    -> {n.Body}");
                }
                Console.WriteLine("---------------------------------------");
            }
        }

        static async Task CreateNote(NetworkStream stream)
        {
            Console.Write("Tytuł: "); string title = Console.ReadLine();
            Console.Write("Treść: "); string body = Console.ReadLine();

            var note = new Note
            {
                Title = title,
                Created = DateTime.Now.ToString("s"),
                Encrypted = true,
                Body = CryptoEngine.Encrypt(body),
                Tags = new List<string> { "new" },
                Version = 1
            };
            await Protocol4P.SendFrameAsync(stream, Protocol4P.TYPE_NOTE, JsonSerializer.Serialize(note));
            Console.WriteLine("Wysłano (czekam na sync serwera...)");
        }

        static async Task EditNote(NetworkStream stream, string title)
        {
            Note n;
            lock (listLock) { n = localNotes.FirstOrDefault(x => x.Title == title); }

            if (n == null) { Console.WriteLine("Brak notatki."); return; }

            Console.WriteLine($"Stara treść: {n.Body}");
            Console.Write("Nowa treść: ");
            string newBody = Console.ReadLine();

            n.Body = CryptoEngine.Encrypt(newBody);
            n.Tags.Add("edited");
            await Protocol4P.SendFrameAsync(stream, Protocol4P.TYPE_NOTE, JsonSerializer.Serialize(n));
            Console.WriteLine("Wysłano edycję...");
        }

        static async Task DeleteNote(NetworkStream stream, string title)
        {
            var notePayload = new Note { Title = title };

            string json = JsonSerializer.Serialize(notePayload);

            // 0x06)
            await Protocol4P.SendFrameAsync(stream, Protocol4P.TYPE_DELETE, json);

            Console.WriteLine($"Wysłano żądanie usunięcia notatki '{title}'...");
        }
    }
}