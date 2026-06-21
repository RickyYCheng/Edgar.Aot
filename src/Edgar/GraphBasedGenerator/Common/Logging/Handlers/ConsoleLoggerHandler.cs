using System;

namespace Edgar.GraphBasedGenerator.Common.Logging.Handlers
{
    public class ConsoleLoggerHandler : ILoggerHandler
    {
        public void Write(string text)
        {
            Console.Write(text);
        }
    }
}