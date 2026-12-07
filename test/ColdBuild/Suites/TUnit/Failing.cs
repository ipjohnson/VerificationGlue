    [Test]
    public async Task Total()
    {
        $Setup$
        await Assert.That(total).IsEqualTo(30);
    }
