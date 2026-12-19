// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using DemaConsulting.FileAssert.Cli;

namespace DemaConsulting.FileAssert.Fuzz.Targets;

/// <summary>
///     Reports that a fuzz input exposed a defect in FileAssert even though no exception escaped the code under test.
/// </summary>
/// <remarks>
///     The safety net that contains an unexpected failure to one file reports it through
///     <see cref="IContext.WriteUnexpectedError"/>, a typed call that looks like an ordinary error to a user. That
///     containment is right for a user and wrong for the fuzzer, which must treat every contained surprise as a bug,
///     so the targets turn the call back into this exception.
/// </remarks>
public sealed class FuzzCrashException : Exception
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="FuzzCrashException"/> class.
    /// </summary>
    /// <param name="message">The description of the defect, including the offending message.</param>
    public FuzzCrashException(string message)
        : base(message)
    {
    }
}
