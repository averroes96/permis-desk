using System;

namespace AutoEcole.Application
{
    public enum LicenceFailure
    {
        None = 0,
        Unreadable = 1,
        BadSignature = 2,
        UnsupportedFormat = 3,
        WrongProduct = 4,
        WrongMachine = 5,
        Incomplete = 6
    }

    public sealed class LicenceDecision
    {
        private LicenceDecision(bool isValid, LicenceFailure failure, string licenceId, string licenseeName, string payloadSha256, string fingerprint, string canonicalText)
        {
            IsValid = isValid;
            Failure = failure;
            LicenceId = licenceId;
            LicenseeName = licenseeName;
            PayloadSha256 = payloadSha256;
            Fingerprint = fingerprint;
            CanonicalText = canonicalText;
        }

        public bool IsValid { get; }

        public LicenceFailure Failure { get; }

        public string LicenceId { get; }

        public string LicenseeName { get; }

        public string PayloadSha256 { get; }

        public string Fingerprint { get; }

        /// <summary>
        /// The accepted licence in its exact file form (the header and two lines), whatever way it arrived: a file, or text
        /// pasted with its lines joined, wrapped or quoted. This is what is kept on disk.
        /// </summary>
        public string CanonicalText { get; }

        public static LicenceDecision Reject(LicenceFailure failure)
        {
            if (failure == LicenceFailure.None)
            {
                throw new ArgumentException("A rejection needs a reason.", nameof(failure));
            }

            return new LicenceDecision(false, failure, "", "", "", "", "");
        }

        public static LicenceDecision Accept(string licenceId, string licenseeName, string payloadSha256, string fingerprint, string canonicalText = "")
        {
            return new LicenceDecision(true, LicenceFailure.None, licenceId, licenseeName, payloadSha256, fingerprint, canonicalText);
        }
    }

    public interface ILicenceVerifier
    {
        LicenceDecision Inspect(string licenceText, string machineFingerprint);
    }

    public sealed class AcceptedLicence
    {
        public string LicenceId { get; set; } = "";

        public string LicenseeName { get; set; } = "";

        public string PayloadSha256 { get; set; } = "";

        public string MachineFingerprint { get; set; } = "";
    }

    public interface ILicenceRecordStore
    {
        string? ActiveLicenceId();

        void Activate(AcceptedLicence licence, Guid userId, string activatedAt);
    }

    public sealed class LicenceActivationService
    {
        private readonly ILicenceVerifier _verifier;
        private readonly ILicenceRecordStore _records;

        public LicenceActivationService(ILicenceVerifier verifier, ILicenceRecordStore records)
        {
            _verifier = verifier;
            _records = records;
        }

        public LicenceDecision Import(string licenceText, string machineFingerprint, Guid userId, string activatedAt)
        {
            var decision = _verifier.Inspect(licenceText, machineFingerprint);
            if (!decision.IsValid)
            {
                return decision;
            }

            _records.Activate(new AcceptedLicence
            {
                LicenceId = decision.LicenceId,
                LicenseeName = decision.LicenseeName,
                PayloadSha256 = decision.PayloadSha256,
                MachineFingerprint = decision.Fingerprint
            }, userId, activatedAt);
            return decision;
        }
    }
}
