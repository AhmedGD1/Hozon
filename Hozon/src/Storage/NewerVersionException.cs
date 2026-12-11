using System.IO;

namespace Hozon;

public sealed class NewerVersionException(string message) : IOException(message)
{
}
