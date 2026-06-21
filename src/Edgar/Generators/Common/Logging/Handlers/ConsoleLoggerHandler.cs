using System;

namespace Edgar.Generators.Common.Logging.Handlers
{
    public class ConsoleLoggerHandler : ILoggerHandler
    {
        public void Write(string text)
        {
            Console.Write(text);
        }
    }
}