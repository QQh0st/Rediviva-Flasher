// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using RedivivaFlasher.Core;

namespace RedivivaFlasher.Core.Tests;

public class StepFailureTests
{
    [Fact]
    public void A_bare_not_found_is_prefixed_with_the_step()
    {
        var error = new InvalidOperationException("Not found");

        Assert.Equal("Locking volume E:. Not found", StepFailure.Format("Locking volume E:", error));
        Assert.Equal("Writing at 1.2 GB. Not found", StepFailure.Format("Writing at 1.2 GB", error));
    }
}
