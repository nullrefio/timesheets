// Each fixture boots the real host; the rate-limit tests and the shared clock-sensitive paths must not interleave.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
