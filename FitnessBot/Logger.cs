using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace FitnessBot
{
    static class Logger
    {
        public static void Message(string message, MessageType type)
        {
            switch (type)
            {
                case MessageType.Info:
                    {
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        break;
                    }
                case MessageType.Error:
                    {
                        Console.ForegroundColor = ConsoleColor.Red;
                        break;
                    }

            }
            Console.WriteLine($"[{DateTime.Now}] {message}");
            Console.ResetColor();
        }
    }

    enum MessageType
    {
        Info,
        Error
    }
}   
