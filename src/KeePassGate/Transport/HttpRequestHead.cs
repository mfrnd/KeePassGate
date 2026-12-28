using System;
using System.Collections.Generic;

namespace KeePassGate.Transport
{
    /// <summary>A request line and its headers, once they have been read and believed.</summary>
    public sealed class HttpRequestHead
    {
        private readonly string _method;
        private readonly string _path;
        private readonly IReadOnlyDictionary<string, string> _query;
        private readonly IDictionary<string, string> _headers;
        private readonly long _contentLength;

        public HttpRequestHead(
            string method,
            string path,
            IReadOnlyDictionary<string, string> query,
            IDictionary<string, string> headers,
            long contentLength)
        {
            _method = method;
            _path = path;
            _query = query;
            _headers = headers;
            _contentLength = contentLength;
        }

        /// <summary>
        /// As sent, case and all. A method is case sensitive, and every method this API declares is
        /// upper case, so `get` is a method nothing declares.
        /// </summary>
        public string Method
        {
            get { return _method; }
        }

        /// <summary>
        /// The absolute path exactly as it arrived, escapes and all, with the query split off.
        /// </summary>
        /// <remarks>
        /// Not decoded here. Whatever matches a path decodes one segment at a time, which is
        /// what keeps a
        /// `%2F` inside the segment that carries it instead of splitting the path somewhere the
        /// caller did not ask for.
        /// </remarks>
        public string Path
        {
            get { return _path; }
        }

        public IReadOnlyDictionary<string, string> Query
        {
            get { return _query; }
        }

        /// <summary>Case insensitive, as headers are.</summary>
        public string GetHeader(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            string value;
            return _headers.TryGetValue(name, out value) ? value : null;
        }

        public long ContentLength
        {
            get { return _contentLength; }
        }
    }

    /// <summary>
    /// The result of trying to read a request: a head, or the status to answer with instead.
    /// </summary>
    public sealed class HttpReadResult
    {
        private readonly HttpRequestHead _head;
        private readonly int _status;
        private readonly string _reason;
        private readonly string _method;

        private HttpReadResult(HttpRequestHead head, int status, string reason, string method)
        {
            _head = head;
            _status = status;
            _reason = reason;
            _method = method;
        }

        /// <summary>The method this was read for, or null when none was read.</summary>
        /// <remarks>
        /// One string on both kinds of result. A request that was read carries its head's own
        /// method, because <see cref="Read"/> takes it from there, and a refusal carries the
        /// method it was refused for. So a caller deciding what an answer may contain asks this
        /// and nothing else, rather than asking whether there is a head first and reaching
        /// through it.
        /// </remarks>
        public string Method
        {
            get { return _method; }
        }

        /// <summary>
        /// The number of bytes of body the peer is sending without waiting to be asked again.
        /// </summary>
        /// <remarks>
        /// These bytes have to be taken off the wire before an answered connection is closed.
        /// Closing a socket while the peer's bytes are still unread is answered by the stack with a
        /// reset, and a reset discards what it has already delivered, so the answer is thrown away
        /// and the caller is left unable to tell a refusal from a gate that is not running.
        ///
        /// Zero when the head named no body, and zero when it carried an `Expect`, because such a
        /// client has sent nothing and is waiting: reading would leave both sides waiting for the
        /// other. Read off the whole head whatever a refusal was decided on, since the request line
        /// and a refused header can both come before the length, and for a head over the cap off
        /// the rest of it, read on to its blank line. Zero for a head the connection cut short,
        /// where nothing more is coming. An `Expect` counts for nothing in an HTTP/1.0 request,
        /// refused for its version, since RFC 9110 section 10.1.1 has a server ignore it there.
        /// </remarks>
        public long Announced { get; private set; }

        public HttpRequestHead Head
        {
            get { return _head; }
        }

        /// <summary>Zero when the request was read. Otherwise what to answer.</summary>
        public int Status
        {
            get { return _status; }
        }

        public string Reason
        {
            get { return _reason; }
        }

        public bool Ok
        {
            get { return _head != null; }
        }

        /// <summary>Nothing arrived at all, so there is nobody to answer.</summary>
        public bool Silent
        {
            get { return _head == null && _status == 0; }
        }

        public static HttpReadResult Read(HttpRequestHead head, long announced)
        {
            if (head == null)
            {
                throw new ArgumentNullException(nameof(head));
            }

            return new HttpReadResult(head, 0, null, head.Method)
            {
                Announced = announced
            };
        }

        /// <summary>A refusal, and the method it was refused for when one was read.</summary>
        /// <remarks>
        /// The method is carried because the answer depends on it: a response to HEAD cannot have
        /// content, and a refusal is a response. It is null for the refusals that happen before a
        /// request line has been read, where there is no method to have identified.
        ///
        /// <see cref="Announced"/> is carried too, for the same kind of reason: the body the head
        /// announced outlives the decision not to serve it.
        /// </remarks>
        public static HttpReadResult Refused(int status, string reason, string method = null, long announced = 0)
        {
            return new HttpReadResult(null, status, reason, method) { Announced = announced };
        }

        /// <summary>The connection ended before a request did. Nothing is written back.</summary>
        public static HttpReadResult Nothing()
        {
            return new HttpReadResult(null, 0, null, null);
        }
    }
}
